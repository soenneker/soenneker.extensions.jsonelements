using System.Collections.Generic;
using System;
using System.Text.Json;
using Soenneker.Tests.Unit;
using System.Threading;

namespace Soenneker.Extensions.JsonElements.Tests;

public sealed class JsonElementExtensionTests : UnitTest
{
    [Test]
    [Arguments(128)]
    [Arguments(512)]
    [Arguments(32768)]
    public async System.Threading.Tasks.Task LongEscapedScalarsPreserveParsing(int padding)
    {
        string spaces = new string(' ', padding);
        using var document = JsonDocument.Parse($"[\"{spaces}\\u0034\\u0032\",\"{spaces}\\u0074rue\",\"{spaces}invalid\"]");
        JsonElement root = document.RootElement;
        await Assert.That(root[0].ToInt()).IsEqualTo(42);
        await Assert.That(root[1].ToBool()).IsTrue();
        await Assert.That(root[2].TryToGuid(out _)).IsFalse();
    }

    [Test]
    public async System.Threading.Tasks.Task BooleanArrayPreservesValuesAndReusesBoxes()
    {
        using var document = JsonDocument.Parse("[true,false,true]");
        var values = (List<object?>)document.RootElement.JsonElementToObject()!;
        await Assert.That((bool)values[0]!).IsTrue();
        await Assert.That((bool)values[1]!).IsFalse();
        await Assert.That(ReferenceEquals(values[0], values[2])).IsTrue();
    }

    [Test]
    public async System.Threading.Tasks.ValueTask ToStr_preserves_high_precision_number_text(CancellationToken cancellationToken)
    {
        const string number = "0.1234567890123456789012345678";
        using JsonDocument document = JsonDocument.Parse(number);

        await Assert.That(document.RootElement.ToStr()).IsEqualTo(number);
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Object_conversion_uses_decimal_before_double(CancellationToken cancellationToken)
    {
        using JsonDocument document = JsonDocument.Parse("0.1234567890123456789012345678");

        object? value = document.RootElement.JsonElementToObject();

        await Assert.That(value).IsTypeOf<decimal>();
    }

    [Test]
    [Arguments("true", true)]
    [Arguments("False", false)]
    [Arguments(" TRUE ", true)]
    [Arguments("fAlSe", false)]
    [Arguments("tr\\u0075e", true)]
    public async System.Threading.Tasks.Task Boolean_strings_preserve_parsing_semantics(string input, bool expected)
    {
        using JsonDocument document = JsonDocument.Parse($"\"{input}\"");
        await Assert.That(document.RootElement.ToBool()).IsEqualTo(expected);
    }

    [Test]
    public async System.Threading.Tasks.Task Escaped_integers_preserve_sign_whitespace_and_overflow()
    {
        JsonElement signed = JsonElement.Parse("\"\\t\\u002d214748364\\u0038 \"");
        JsonElement overflow = JsonElement.Parse("\"214748364\\u0038\"");
        await Assert.That(signed.ToInt()).IsEqualTo(int.MinValue);
        await Assert.That(overflow.TryToInt(out int result)).IsFalse();
        await Assert.That(result).IsEqualTo(0);
    }

    [Test]
    public async System.Threading.Tasks.Task Nonstandard_formats_use_the_decoded_value()
    {
        var expected = new Guid("45a53566-471e-4241-ad89-e70924204982");
        JsonElement guid = JsonElement.Parse("\"45a53566471e4241ad89e7092420498\\u0032\"");
        JsonElement date = JsonElement.Parse("\"12\\/31\\/2024\"");
        JsonElement offset = JsonElement.Parse("\"12/31/2024 10:30 +03:00\"");
        await Assert.That(guid.ToGuid()).IsEqualTo(expected);
        await Assert.That(guid.TryToGuid(out Guid parsed)).IsTrue();
        await Assert.That(parsed).IsEqualTo(expected);
        await Assert.That(date.ToDateTime()).IsEqualTo(new DateTime(2024, 12, 31));
        await Assert.That(offset.ToDateTimeOffset().Offset).IsEqualTo(TimeSpan.FromHours(3));
    }

    [Test]
    public async System.Threading.Tasks.Task Boolean_strings_support_long_padding_and_surrogate_pairs()
    {
        JsonElement padded = JsonElement.Parse("\"" + new string(' ', 300) + "tRuE\"");
        JsonElement emoji = JsonElement.Parse("\"\\uD83D\\uDE80\"");
        await Assert.That(padded.ToBool()).IsTrue();
        await Assert.That(emoji.TryToBool(out _)).IsFalse();
    }
}
