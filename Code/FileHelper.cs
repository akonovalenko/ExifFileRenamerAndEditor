using System;

namespace ExifImageRenamer.Code
{
    /// <summary>
    /// Provides helpers for validating and sanitizing file names for use on Windows.
    /// </summary>
    internal static class FileHelper
    {
        /// <summary>
        /// Replaces characters that are not valid in Windows file names and handles
        /// reserved DOS device names. The extension is kept separately by ProcessingFileInfo.
        /// </summary>
        internal static string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return string.Empty;

            var chars = fileName.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] < 32 || chars[i] == '<' || chars[i] == '>' ||
                    chars[i] == ':' || chars[i] == '"' || chars[i] == '/' ||
                    chars[i] == '\\' || chars[i] == '|' || chars[i] == '?' || chars[i] == '*')
                    chars[i] = '_';
            }

            var result = new string(chars).Trim().TrimEnd('.');
            if (result.Length == 0)
                return string.Empty;

            var deviceName = result.Split('.')[0].TrimEnd(' ', '.');
            if (IsReservedDeviceName(deviceName))
                result = "_" + result;

            return result;
        }

        /// <summary>
        /// Determines whether a name is a reserved device name.
        /// </summary>
        /// <remarks>Reserved names include CON, PRN, AUX, NUL, CONIN$, CONOUT$, and COM1 through COM9 or
        /// LPT1 through LPT9, without regard to character casing.</remarks>
        /// <param name="name">The name to evaluate.</param>
        /// <returns><see langword="true"/> when <paramref name="name"/> is reserved; otherwise, <see langword="false"/>.</returns>
        internal static bool IsReservedDeviceName(string name)
        {
            if (string.Equals(name, "CON", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "PRN", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "AUX", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "NUL", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "CONIN$", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "CONOUT$", StringComparison.OrdinalIgnoreCase))
                return true;

            return name.Length == 4 &&
                (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
                name[3] >= '1' && name[3] <= '9';
        }
    }
}
