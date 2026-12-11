using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestGuidDateTimeNull
{
    [TestMethod]
    public void Serialize_Deserialize_Guid_RoundTrip()
    {
        var guid = Guid.NewGuid();
        var original = new GuidWrapper { Value = guid };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<GuidWrapper>(stream)!;
        Assert.AreEqual(guid, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_DateTimeUtc_RoundTrip()
    {
        var date = new DateTime(2024, 6, 15, 14, 30, 45, DateTimeKind.Utc);
        var original = new DateTimeWrapper { Value = date };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DateTimeWrapper>(stream)!;
        Assert.AreEqual(date, actual.Value);
        Assert.AreEqual(DateTimeKind.Utc, actual.Value.Kind);
    }

    [TestMethod]
    public void Serialize_Deserialize_DateTimeLocal_RoundTrip()
    {
        var date = new DateTime(2024, 6, 15, 14, 30, 45, DateTimeKind.Local);
        var original = new DateTimeWrapper { Value = date };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DateTimeWrapper>(stream)!;
        Assert.AreEqual(date, actual.Value);
        Assert.AreEqual(DateTimeKind.Local, actual.Value.Kind);
    }

    [TestMethod]
    public void Serialize_Deserialize_TopLevelNull_RoundTrip()
    {
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, (Person?)null);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<Person?>(stream);
        Assert.IsNull(actual);
    }

    public class GuidWrapper { public Guid Value { get; set; } }
    public class DateTimeWrapper { public DateTime Value { get; set; } }
    public class Person { public int Id { get; set; } public string? Name { get; set; } }
}