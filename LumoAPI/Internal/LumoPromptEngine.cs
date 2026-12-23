using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace LumoAPI.Internal;

internal sealed class LumoPromptEngine : ILumoPromptEngine
{
    /// <summary>
    /// Normalizes a prompt and describes the expected JSON response shape for <typeparamref name="T"/>.
    /// Custom JSON converters may require additional instructions about their JSON format.
    /// </summary>
    public Task<string> Sanitize<T>(string prompt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        var normalized = (prompt ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var schema = new JsonShapeBuilder().Build(typeof(T));
        return Task.FromResult(
            $"{normalized}\n\nReturn exactly one valid JSON value matching the following JSON schema. " +
            "Do not include Markdown, code fences, or any explanation outside the JSON value.\n" +
            schema.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private sealed class JsonShapeBuilder
    {
        private readonly Dictionary<Type, string> _names = new();
        private readonly JsonObject _definitions = new();

        public JsonObject Build(Type type)
        {
            var schema = Describe(type);
            if (_definitions.Count > 0)
                schema["$defs"] = _definitions;
            return schema;
        }

        private JsonObject Describe(Type type)
        {
            var underlyingType = Nullable.GetUnderlyingType(type);
            if (underlyingType is not null)
                return NullableSchema(Describe(underlyingType));

            if (type.IsEnum)
                return new JsonObject { ["type"] = "string", ["description"] = $"A {type.Name} enum value." };

            if (type == typeof(byte) || type == typeof(sbyte) ||
                type == typeof(short) || type == typeof(ushort) || type == typeof(int) ||
                type == typeof(uint) || type == typeof(long) || type == typeof(ulong) ||
                type == typeof(System.Numerics.BigInteger))
                return TypeSchema("integer");
            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                return TypeSchema("number");
            if (type == typeof(bool))
                return TypeSchema("boolean");
            if (type == typeof(string) || type == typeof(char) || type == typeof(Guid) ||
                type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan) ||
                type == typeof(Uri) || type == typeof(byte[]))
                return TypeSchema("string");

            if (type == typeof(object))
                return new JsonObject();

            if (_names.TryGetValue(type, out var existingName))
                return Reference(existingName);

            if (TryGetDictionaryValueType(type, out var dictionaryValueType))
            {
                var name = AddDefinition(type);
                _definitions[name] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = dictionaryValueType is null
                        ? new JsonObject()
                        : Describe(dictionaryValueType)
                };
                return Reference(name);
            }

            if (TryGetEnumerableElementType(type, out var elementType))
            {
                var name = AddDefinition(type);
                _definitions[name] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = elementType is null ? new JsonObject() : Describe(elementType)
                };
                return Reference(name);
            }

            if (!type.IsClass && !type.IsValueType)
                return new JsonObject();

            var typeName = AddDefinition(type);
            var definition = new JsonObject();
            _definitions[typeName] = definition;

            var properties = new JsonObject();
            var required = new JsonArray();
            var nullability = new NullabilityInfoContext();

            foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.GetMethod is null || property.SetMethod is null)
                    continue;
                if (property.GetCustomAttribute<JsonIgnoreAttribute>() is not null)
                    continue;

                var propertyName = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? property.Name;
                var propertySchema = Describe(property.PropertyType);
                var isNullable = !property.PropertyType.IsValueType &&
                    nullability.Create(property).WriteState != NullabilityState.NotNull;
                if (isNullable)
                    propertySchema = NullableSchema(propertySchema);

                properties[propertyName] = propertySchema;
                if (!isNullable || property.GetCustomAttribute<RequiredMemberAttribute>() is not null)
                    required.Add(propertyName);
            }

            definition["type"] = "object";
            definition["properties"] = properties;
            if (required.Count > 0)
                definition["required"] = required;
            return Reference(typeName);
        }

        private string AddDefinition(Type type)
        {
            var name = $"type{_names.Count + 1}";
            _names.Add(type, name);
            return name;
        }

        private static bool TryGetDictionaryValueType(Type type, out Type? valueType)
        {
            var dictionaryType = type.GetInterfaces()
                .Concat([type])
                .FirstOrDefault(candidate =>
                    candidate.IsGenericType &&
                    (candidate.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                     candidate.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));

            if (dictionaryType is null)
            {
                valueType = null;
                return false;
            }

            valueType = dictionaryType.GetGenericArguments()[1];
            return true;
        }

        private static bool TryGetEnumerableElementType(Type type, out Type? elementType)
        {
            if (type.IsArray)
            {
                elementType = type.GetElementType();
                return true;
            }

            if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type))
            {
                elementType = null;
                return false;
            }

            var enumerableType = type.GetInterfaces()
                .Concat([type])
                .FirstOrDefault(candidate =>
                    candidate.IsGenericType &&
                    candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>));

            elementType = enumerableType?.GetGenericArguments()[0];
            return true;
        }

        private static JsonObject TypeSchema(string type) => new() { ["type"] = type };

        private static JsonObject NullableSchema(JsonObject schema) => new()
        {
            ["anyOf"] = new JsonArray(schema, TypeSchema("null"))
        };

        private static JsonObject Reference(string name) => new() { ["$ref"] = $"#/$defs/{name}" };
    }
}
