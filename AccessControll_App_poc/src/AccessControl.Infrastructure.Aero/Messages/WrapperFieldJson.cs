using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace AccessControl.Infrastructure.Aero.Messages;

/// <summary>
/// Writes a wrapper reply body (one of <c>SCPReplyMessage</c>'s classes) as JSON with the wrapper's own field names, so
/// a transaction or reply is stored complete without one mapping per type (docs/plans/step-9a-part1-controller-activity-log.md
/// §3.3). Text buffers (<c>char[]</c>) become text up to the first NUL, byte buffers become hex, numbers stay numbers,
/// nested bodies become objects. Runs in the reply loop, so it never throws: a body it cannot read is reported in the JSON.
/// </summary>
internal static class WrapperFieldJson
{
    private const int MaxDepth = 4;

    private static readonly ConcurrentDictionary<Type, FieldInfo[]> Fields = new();

    public static string? ToJson(object? body)
    {
        if (body is null)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                WriteValue(writer, body, depth: 0);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (Exception exception)
        {
            // A decoding gap must not cost the row: keep what we know about the failure instead.
            return JsonSerializer.Serialize(new { decodeError = $"{body.GetType().Name}: {exception.GetType().Name}" });
        }
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value, int depth)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                return;
            case char[] text:
                writer.WriteStringValue(Text(text));
                return;
            case byte[] bytes:
                writer.WriteStringValue(Convert.ToHexString(bytes));
                return;
            case string text:
                writer.WriteStringValue(text.TrimEnd('\0'));
                return;
            case bool flag:
                writer.WriteBooleanValue(flag);
                return;
            case Enum enumValue:
                writer.WriteNumberValue(Convert.ToInt64(enumValue, System.Globalization.CultureInfo.InvariantCulture));
                return;
            case byte or sbyte or short or ushort or int or uint or long:
                writer.WriteNumberValue(Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
                return;
            case ulong unsigned:
                writer.WriteNumberValue(unsigned);
                return;
            case float or double or decimal:
                writer.WriteNumberValue(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture));
                return;
            case char character:
                writer.WriteStringValue(character == '\0' ? string.Empty : character.ToString());
                return;
            case IntPtr:
                writer.WriteNullValue();  // a native address means nothing outside the process
                return;
            case Array array:
                writer.WriteStartArray();
                foreach (var item in array)
                {
                    WriteValue(writer, item, depth + 1);
                }

                writer.WriteEndArray();
                return;
        }

        if (depth >= MaxDepth)
        {
            writer.WriteStringValue(value.GetType().Name);
            return;
        }

        writer.WriteStartObject();
        foreach (var field in Fields.GetOrAdd(value.GetType(), type => type.GetFields(BindingFlags.Public | BindingFlags.Instance)))
        {
            writer.WritePropertyName(field.Name);
            WriteValue(writer, field.GetValue(value), depth + 1);
        }

        writer.WriteEndObject();
    }

    /// <summary>Fixed text buffers are NUL-padded: keep the text before the first NUL.</summary>
    private static string Text(char[] buffer)
    {
        var end = Array.IndexOf(buffer, '\0');
        return new string(buffer, 0, end < 0 ? buffer.Length : end);
    }
}
