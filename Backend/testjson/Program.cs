using System;
using System.Text.Json;
using System.Text.Json.Serialization;

[JsonDerivedType(typeof(Derived))]
public abstract record BaseClass
{
    public string BaseProp { get; init; } = "Base";
}

public sealed record Derived : BaseClass
{
    public string DerivedProp { get; init; } = "Derived";
}

public class Program
{
    public static void Main()
    {
        BaseClass obj = new Derived();
        Console.WriteLine(JsonSerializer.Serialize(obj));
    }
}
