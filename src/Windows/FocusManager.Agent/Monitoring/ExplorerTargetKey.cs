using System.Globalization;
using FocusManager.Platform.Windows;

namespace FocusManager.Agent.Monitoring;

internal static class ExplorerTargetKey
{
    public static string Format(int windowHandle, int shellWindowIndex)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{windowHandle}:{shellWindowIndex}");
    }

    public static FolderOpenedEventArgs ToEventArgs(string targetKey, string folderPath)
    {
        if (!string.IsNullOrWhiteSpace(targetKey))
        {
            var separatorIndex = targetKey.IndexOf(':');
            if (separatorIndex > 0 &&
                int.TryParse(targetKey.AsSpan(0, separatorIndex), NumberStyles.Integer, CultureInfo.InvariantCulture, out var windowHandle) &&
                int.TryParse(targetKey.AsSpan(separatorIndex + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var shellWindowIndex))
            {
                return new FolderOpenedEventArgs(folderPath, windowHandle, shellWindowIndex);
            }
        }

        return new FolderOpenedEventArgs(folderPath);
    }
}
