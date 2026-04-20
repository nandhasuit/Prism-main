namespace Prism.Pipeline.Core.Contracts;

/// <summary>
/// Maps a single raw record (field dictionary from the file reader) to a
/// strongly-typed canonical model of type <typeparamref name="TCanonical"/>.
/// </summary>
/// <typeparam name="TSource">Source domain object from the credit union file.</typeparam>
/// <typeparam name="TCanonical">Canonical target model defined by Prism.</typeparam>
public interface IDataMapper<in TSource, out TCanonical>
{
    TCanonical Map(TSource source);
}
