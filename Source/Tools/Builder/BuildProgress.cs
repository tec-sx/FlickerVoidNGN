namespace FlickerVoid.Tools.Builder;

/// <summary>Hears a file, by its path under the source folder, as the builder starts it: <paramref name="done"/> of the <paramref name="total"/> files to build came before it.</summary>
public delegate void BuildProgress(string path, int done, int total);
