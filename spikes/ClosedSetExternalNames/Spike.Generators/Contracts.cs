namespace Spike.Generators;

/// <summary>The marker: a set whose members are its public static readonly fields of its own type.</summary>
public interface INamedSet<TSelf> where TSelf : class, INamedSet<TSelf>
{
    string Name { get; }
}

/// <summary>Candidate A: the external name declared on the field.</summary>
[AttributeUsage(AttributeTargets.Field, Inherited = false)]
public sealed class MemberNameAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>Candidates B and C: the external name, or a key of any type, as a constructor argument the set keeps.</summary>
public interface IKeyed<out TKey>
{
    TKey Key { get; }
}
