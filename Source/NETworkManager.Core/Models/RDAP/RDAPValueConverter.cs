using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NETworkManager.Models.RDAP;

/// <summary>
///     Reads a text, number or boolean, but also accepts other types sent by some servers, so a single wrong member
///     doesn't make the whole response invalid: the values of an array are joined (text) or the first one is used, an
///     object or a value that can't be converted is ignored.
/// </summary>
public class RDAPValueConverter : JsonConverter
{
    public override bool CanWrite => false;

    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(string) || objectType == typeof(int?) || objectType == typeof(long?) ||
               objectType == typeof(bool?);
    }

    public override object ReadJson(JsonReader reader, Type objectType, object existingValue,
        JsonSerializer serializer)
    {
        var token = JToken.Load(reader);

        var values = (token is JArray array ? array.OfType<JValue>() : new[] { token }.OfType<JValue>())
            .Where(x => x.Value != null).ToList();

        if (values.Count == 0)
            return null;

        if (objectType == typeof(string))
            return string.Join(", ", values);

        try
        {
            return values[0].ToObject(objectType);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or OverflowException or ArgumentException
                                       or InvalidCastException)
        {
            return null;
        }
    }

    public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
    {
        throw new NotSupportedException();
    }
}
