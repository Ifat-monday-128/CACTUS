namespace DownloadBackup.Core;

public sealed record ValidationResult(bool IsValid, string Message)
{
    public static ValidationResult Success() => new(true, "");
    public static ValidationResult Failure(string message) => new(false, message);
}

public sealed class PathValidator
{
    public ValidationResult Validate(string source, string destination)
    {
        if (string.IsNullOrWhiteSpace(source))
            return ValidationResult.Failure("Choose a source folder.");
        if (string.IsNullOrWhiteSpace(destination))
            return ValidationResult.Failure("Choose a destination folder.");

        try
        {
            var sourceFull = Normalize(source);
            var destinationFull = Normalize(destination);
            if (string.Equals(sourceFull, destinationFull, StringComparison.OrdinalIgnoreCase))
                return ValidationResult.Failure("Source and destination must be different folders.");
            if (IsWithin(destinationFull, sourceFull))
                return ValidationResult.Failure("The destination cannot be inside the source folder.");
            if (IsWithin(sourceFull, destinationFull))
                return ValidationResult.Failure("The source cannot be inside the destination folder.");
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return ValidationResult.Failure($"One of the folder paths is invalid: {ex.Message}");
        }

        return ValidationResult.Success();
    }

    public string GetSafeDestinationPath(string destinationRoot, string relativePath)
    {
        var root = Normalize(destinationRoot);
        var combined = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!IsWithin(combined, root) && !string.Equals(combined, root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A source item resolved outside the destination folder.");
        return combined;
    }

    private static string Normalize(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool IsWithin(string candidate, string parent)
    {
        var prefix = Path.TrimEndingDirectorySeparator(parent) + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
