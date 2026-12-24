using System.Text.Json;
using System.Text.Json.Serialization;

namespace July.Services.Shared.Enumeraciones;

/// <summary>Las enumeraciones viajan en JSON con su valor de CLS-01 (por ejemplo <c>NO_SOCIO</c>).</summary>
public sealed class ValorClsJson : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Convertidor<>).MakeGenericType(typeToConvert))!;

    private sealed class Convertidor<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var texto = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
            foreach (var valor in Enum.GetValues<TEnum>())
            {
                if (ValorCls.De(valor) == texto)
                {
                    return valor;
                }
            }

            throw new JsonException($"Valor no válido para {typeof(TEnum).Name}.");
        }

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            writer.WriteStringValue(ValorCls.De(value));
    }
}
