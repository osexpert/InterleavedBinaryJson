using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestComplexObjects
{
    [TestMethod]
    public void Serialize_Deserialize_NestedObject_RoundTrip()
    {
        var original = new Person
        {
            Id = 1,
            Name = "Alice",
            Address = new Address
            {
                Street = "Main St",
                City = "Springfield",
                Zip = "12345"
            }
        };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<Person>(stream)!;
        Assert.AreEqual(1, actual.Id);
        Assert.AreEqual("Alice", actual.Name);
        Assert.IsNotNull(actual.Address);
        Assert.AreEqual("Main St", actual.Address.Street);
        Assert.AreEqual("Springfield", actual.Address.City);
        Assert.AreEqual("12345", actual.Address.Zip);
    }

    [TestMethod]
    public void Serialize_Deserialize_NullNestedObject_RoundTrip()
    {
        var original = new Person
        {
            Id = 2,
            Name = "Bob",
            Address = null!
        };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<Person>(stream)!;
        Assert.AreEqual(2, actual.Id);
        Assert.AreEqual("Bob", actual.Name);
        Assert.IsNull(actual.Address);
    }

    [TestMethod]
    public void Serialize_Deserialize_ListOfObjects_RoundTrip()
    {
        var original = new Team
        {
            Name = "Developers",
            Members = new List<Person>
            {
                new Person { Id = 1, Name = "Alice" },
                new Person { Id = 2, Name = "Bob" }
            }
        };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<Team>(stream)!;
        Assert.AreEqual("Developers", actual.Name);
        Assert.IsNotNull(actual.Members);
        Assert.AreEqual(2, actual.Members.Count);
        Assert.AreEqual(1, actual.Members[0].Id);
        Assert.AreEqual("Alice", actual.Members[0].Name);
        Assert.AreEqual(2, actual.Members[1].Id);
        Assert.AreEqual("Bob", actual.Members[1].Name);
    }

    [TestMethod]
    public void Serialize_Deserialize_EmptyList_RoundTrip()
    {
        var original = new Team { Name = "Empty", Members = new List<Person>() };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<Team>(stream)!;
        Assert.AreEqual("Empty", actual.Name);
        Assert.IsNotNull(actual.Members);
        Assert.AreEqual(0, actual.Members.Count);
    }

    [TestMethod]
    public void Serialize_Deserialize_NullList_RoundTrip()
    {
        var original = new Team { Name = "NullList", Members = null! };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<Team>(stream)!;
        Assert.AreEqual("NullList", actual.Name);
        Assert.IsNull(actual.Members);
    }

    [TestMethod]
    public void Serialize_Deserialize_Dictionary_RoundTrip()
    {
        var original = new StringDictionary
        {
            Entries = new Dictionary<string, string>
            {
                ["key1"] = "value1",
                ["key2"] = "value2"
            }
        };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<StringDictionary>(stream)!;
        Assert.IsNotNull(actual.Entries);
        Assert.AreEqual(2, actual.Entries!.Count);
        Assert.AreEqual("value1", actual.Entries!["key1"]);
        Assert.AreEqual("value2", actual.Entries!["key2"]);
    }

    public class Person
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public Address? Address { get; set; }
    }

    public class Address
    {
        public string? Street { get; set; }
        public string? City { get; set; }
        public string? Zip { get; set; }
    }

    public class Team
    {
        public string? Name { get; set; }
        public List<Person>? Members { get; set; }
    }

    public class StringDictionary
    {
        public Dictionary<string, string>? Entries { get; set; }
    }
}