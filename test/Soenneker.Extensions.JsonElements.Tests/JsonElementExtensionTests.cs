using System.Collections.Generic;
using System;
using System.Text.Json;
using Soenneker.Tests.Unit;
using System.Threading;

namespace Soenneker.Extensions.JsonElements.Tests;

public sealed class JsonElementExtensionTests : UnitTest
{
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
}
