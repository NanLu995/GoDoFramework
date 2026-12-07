using System;

namespace GoDo;

internal static class IdentifierValidation
{
    internal static void RequireUntrimmed(string value, string whitespaceMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!string.Equals(value, value.Trim(), StringComparison.Ordinal))
            throw new ArgumentException(whitespaceMessage, nameof(value));
    }
}
