using System.Text.Json.Serialization.Metadata;
using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Soenneker.Extensions.JsonElements;

/// <summary>
/// High-performance, convenience extension methods for <see cref="JsonElement"/>.
/// </summary>
public static class JsonElementsExtension
{
    private const int _textBufferSize = 128;
    private static readonly object _boxedTrue = true;
    private static readonly object _boxedFalse = false;
    private const NumberStyles _intStyles = NumberStyles.Integer;

    /// <summary>True if element is Null or Undefined.</summary>
    /// <returns>True if element is Null or Undefined.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNullOrUndefined(this JsonElement element)
        => element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;

    /// <summary>
    /// Fast int conversion. Supports JSON numbers and numeric strings.
    /// Throws on invalid input (keeps the "ToX" semantics).
    /// </summary>
    /// <returns>Fast int conversion. Supports JSON numbers and numeric strings. Throws on invalid input (keeps the "ToX" semantics).</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ToInt(this JsonElement element)
    {
        if (TryGetInt32(element, out int value))
            return value;

        ThrowFormat("int", element);
        return 0;
    }

    /// <summary>
    /// Fast bool conversion. Supports JSON booleans and "true"/"false" strings (case-insensitive).
    /// Throws on invalid input.
    /// </summary>
    /// <returns>Fast bool conversion. Supports JSON booleans and "true"/"false" strings (case-insensitive). Throws on invalid input.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool ToBool(this JsonElement element)
    {
        if (TryGetBoolean(element, out bool value))
            return value;

        ThrowFormat("bool", element);
        return false;
    }

    /// <summary>
    /// Fast Guid conversion. Supports JSON string GUIDs.
    /// Throws on invalid input.
    /// </summary>
    /// <returns>Fast Guid conversion. Supports JSON string GUIDs. Throws on invalid input.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Guid ToGuid(this JsonElement element)
    {
        if (element.TryToGuid(out Guid guid))
            return guid;

        ThrowFormat("Guid", element);
        return Guid.Empty;
    }

    /// <summary>
    /// Fast DateTime conversion. Supports JSON string values (ISO 8601 preferred).
    /// Throws on invalid input.
    /// </summary>
    /// <returns>Fast DateTime conversion. Supports JSON string values (ISO 8601 preferred). Throws on invalid input.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTime ToDateTime(this JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            if (element.TryGetDateTime(out DateTime dt))
                return dt;

            if (DateTime.TryParse(ReadText(element, stackalloc char[_textBufferSize]), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out DateTime parsed))
                return parsed;
        }

        ThrowFormat("DateTime", element);
        return default;
    }

    /// <summary>
    /// Fast DateTimeOffset conversion. Supports JSON string values (ISO 8601 preferred).
    /// Throws on invalid input.
    /// </summary>
    /// <returns>Fast DateTimeOffset conversion. Supports JSON string values (ISO 8601 preferred). Throws on invalid input.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DateTimeOffset ToDateTimeOffset(this JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            if (element.TryGetDateTimeOffset(out DateTimeOffset dto))
                return dto;

            if (DateTimeOffset.TryParse(ReadText(element, stackalloc char[_textBufferSize]), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out DateTimeOffset parsed))
                return parsed;
        }

        ThrowFormat("DateTimeOffset", element);
        return default;
    }

    /// <summary>
    /// Returns a string view of the element with minimal work/allocations.
    /// - String: returns the JSON string value.
    /// - Number: uses TryGetInt64/TryGetDouble to avoid serializing the element.
    /// - True/False: returns "true"/"false".
    /// - Null/Undefined: returns "" (or change to null if you prefer).
    /// - Object/Array: returns raw JSON via GetRawText() (allocates a string, but avoids formatting).
    /// </summary>
    /// <returns>A string view of the element with minimal work/allocations. - String: returns the JSON string value. - Number: uses TryGetInt64/TryGetDouble to avoid serializing the element. - True/False: returns "true"/"false". - Null/Undefined: returns "" (or change to null if you prefer). - Object/Array: returns raw JSON via GetRawText() (allocates a string, but avoids formatting).</returns>
    [Pure]
    public static string ToStr(this JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return element.GetString()!;

            case JsonValueKind.Number:
                // Normalize integral values while preserving the exact JSON token for other numbers.
                if (element.TryGetInt64(out long l))
                    return l.ToString(CultureInfo.InvariantCulture);
                return element.GetRawText();

            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";

            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return string.Empty;

            default:
                // Object/Array: raw JSON (still allocates, but avoids serializer formatting work).
                return element.GetRawText();
        }
    }

    /// <summary>
    /// Deserializes the element to <typeparamref name="T"/> using Web defaults.
    /// Note: this can be expensive because it deserializes from the element (often via raw text).
    /// Prefer explicit getters / TryGet methods for primitives.
    /// </summary>
    /// <returns>Deserializes the element to <typeparamref name="T"/> using Web defaults. Note: this can be expensive because it deserializes from the element (often via raw text). Prefer explicit getters / TryGet methods for primitives.</returns>
    [Pure]
    [RequiresUnreferencedCode("JSON deserialization requires reflection. Use the overload accepting JsonTypeInfo<T> for trimming.")]
    [RequiresDynamicCode("JSON deserialization may require runtime code generation. Use the overload accepting JsonTypeInfo<T> for Native AOT.")]
    public static T? To<T>(this JsonElement element)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return default;

        // In .NET 8+ this uses JsonTypeInfo if provided; otherwise it may go through raw text.
        return element.Deserialize<T>(JsonSerializerOptions.Web);
    }

    /// <summary>
    /// Deserializes the element with explicit metadata, allowing source-generated metadata in Native AOT applications.
    /// Null or undefined elements return default.
    /// </summary>
    [Pure]
    public static T? To<T>(this JsonElement element, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        return element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? default : element.Deserialize(typeInfo);
    }

    /// <summary>
    /// Attempts to read a JSON number or numeric string as a 32-bit integer.
    /// </summary>
    /// <param name="element">The JSON element to read.</param>
    /// <param name="value">Receives the parsed value when conversion succeeds.</param>
    /// <returns>True when an integer was read successfully.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryToInt(this JsonElement element, out int value)
        => TryGetInt32(element, out value);

    /// <summary>
    /// Attempts to read a JSON Boolean or Boolean string.
    /// </summary>
    /// <param name="element">The JSON element to read.</param>
    /// <param name="value">Receives the parsed value when conversion succeeds.</param>
    /// <returns>True when a Boolean was read successfully.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryToBool(this JsonElement element, out bool value)
        => TryGetBoolean(element, out value);

    /// <summary>
    /// Attempts to read a JSON string as a GUID.
    /// </summary>
    /// <param name="element">The JSON element to read.</param>
    /// <param name="value">Receives the parsed value when conversion succeeds.</param>
    /// <returns>True when a GUID was read successfully.</returns>
    [Pure, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryToGuid(this JsonElement element, out Guid value)
    {
        if (element.ValueKind == JsonValueKind.String)
            return element.TryGetGuid(out value) || TryParseGuid(element, out value);

        value = Guid.Empty;
        return false;
    }

    /// <summary>
    /// Converts a JSON element to a corresponding .NET object representation.
    /// </summary>
    /// <remarks>This method recursively converts the structure of the JSON element. Property names are
    /// preserved as dictionary keys, and array elements are converted to a list. Numeric values are returned as
    /// <see cref="long"/>, <see cref="decimal"/>, or <see cref="double"/> when representable; otherwise their raw JSON text is preserved.</remarks>
    /// <param name="element">The JSON element to convert.</param>
    /// <returns>A .NET object representing the JSON value. Returns a dictionary for JSON objects, a list for arrays, a string
    /// for string values, a numeric type for numbers, a Boolean for true or false, or null for null or undefined
    /// values.</returns>
    [Pure]
    public static object? JsonElementToObject(this JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var dict = new Dictionary<string, object?>(element.GetPropertyCount(), StringComparer.Ordinal);

                foreach (JsonProperty p in element.EnumerateObject())
                    dict[p.Name] = p.Value.JsonElementToObject();

                return dict;
            }

            case JsonValueKind.Array:
            {
                int len = element.GetArrayLength();
                var list = new List<object?>(len);

                foreach (JsonElement item in element.EnumerateArray())
                    list.Add(item.JsonElementToObject());

                return list;
            }

            case JsonValueKind.String:
                return element.GetString();

            case JsonValueKind.Number:
                if (element.TryGetInt64(out long integer))
                    return integer;
                if (element.TryGetDecimal(out decimal decimalValue))
                    return decimalValue;
                if (element.TryGetDouble(out double doubleValue))
                    return doubleValue;
                return element.GetRawText();

            case JsonValueKind.True:
                return _boxedTrue;

            case JsonValueKind.False:
                return _boxedFalse;

            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
            default:
                return null;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryGetInt32(in JsonElement element, out int value)
    {
        JsonValueKind kind = element.ValueKind;
        if (kind == JsonValueKind.Number)
            return element.TryGetInt32(out value);
        if (kind == JsonValueKind.String)
        {
            ReadOnlySpan<byte> raw = JsonMarshal.GetRawUtf8Value(element)[1..^1];
            if (!raw.Contains((byte)'\\') && Ascii.IsValid(raw))
                return int.TryParse(raw, _intStyles, CultureInfo.InvariantCulture, out value);

            return TryParseEncodedInteger(element, out value);
        }

        value = 0;
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryGetBoolean(in JsonElement element, out bool value)
    {
        JsonValueKind kind = element.ValueKind;
        if (kind is JsonValueKind.True or JsonValueKind.False)
        {
            value = kind == JsonValueKind.True;
            return true;
        }

        if (kind == JsonValueKind.String)
        {
            ReadOnlySpan<byte> raw = JsonMarshal.GetRawUtf8Value(element)[1..^1];
            if (Ascii.EqualsIgnoreCase(raw, "true"u8))
            {
                value = true;
                return true;
            }
            if (Ascii.EqualsIgnoreCase(raw, "false"u8))
            {
                value = false;
                return true;
            }

            return TryParseEncodedBoolean(element, out value);
        }

        value = false;
        return false;
    }

    private static bool TryParseGuid(JsonElement element, out Guid value) =>
        Guid.TryParse(ReadText(element, stackalloc char[_textBufferSize]), out value);

    private static bool TryParseEncodedInteger(JsonElement element, out int value) =>
        int.TryParse(ReadText(element, stackalloc char[_textBufferSize]), _intStyles, CultureInfo.InvariantCulture, out value);

    private static bool TryParseEncodedBoolean(JsonElement element, out bool value) =>
        bool.TryParse(ReadText(element, stackalloc char[_textBufferSize]), out value);

    private static ReadOnlySpan<char> ReadText(JsonElement element, Span<char> buffer)
    {
        ReadOnlySpan<byte> json = JsonMarshal.GetRawUtf8Value(element);
        ReadOnlySpan<byte> raw = json[1..^1];
        if (raw.Length > buffer.Length)
            return element.GetString();

        if (!raw.Contains((byte)'\\') && Ascii.ToUtf16(raw, buffer, out int count) == System.Buffers.OperationStatus.Done)
            return buffer[..count];

        // JsonElement already validated the hex escapes. Leave surrogate handling to the reader.
        int written = 0;
        while (!raw.IsEmpty)
        {
            if (raw[0] != '\\' && raw[0] < 128)
            {
                buffer[written++] = (char)raw[0];
                raw = raw[1..];
            }
            else if (raw.Length >= 6 && raw.StartsWith("\\u"u8) &&
                     ushort.TryParse(raw.Slice(2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code) &&
                     !char.IsSurrogate((char)code))
            {
                buffer[written++] = (char)code;
                raw = raw[6..];
            }
            else
                break;
        }

        if (raw.IsEmpty)
            return buffer[..written];

        var reader = new Utf8JsonReader(json);
        reader.Read();
        return buffer[..reader.CopyString(buffer)];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowFormat(string target, JsonElement element)
        => throw new FormatException($"JsonElement could not be converted to {target}. ValueKind={element.ValueKind}.");
}
