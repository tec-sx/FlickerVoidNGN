namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>A data asset that knows the mistakes it can be written with, which the content check reports beside its own.</summary>
public interface ICheckedContent
{
    /// <summary>Adds a sentence to <paramref name="problems"/> for each mistake, such as an offer without an input.</summary>
    void Check(ICollection<string> problems);
}
