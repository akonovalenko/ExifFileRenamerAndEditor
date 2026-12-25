using System;

namespace ExifFileRenamer
{
    /// <summary>
    /// Image file name factory
    /// </summary>
    /// <author>Alexey Konovalenko</created>
    /// <created>28/12/2008</created>
    internal class FileNameFactory
    {

        #region Public methods

        /// <summary>
        /// Creates the file name for the image file based on the provided template and file information.
        /// </summary>
        /// <param name="appFileNameTemplate">The file name template.</param>
        /// <param name="imageFile">The image file information.</param>
        /// <param name="fileNumber">The file number.</param>
        public void Create(FileNameTemplateFactory appFileNameTemplate, IProcessingFileInfo imageFile, int fileNumber)
        {
            var fileItem = imageFile as ProcessingFileInfo;
            if (fileItem == null)
                return;

            var dateTime = this.CreateExifDateTime(appFileNameTemplate, fileItem);

            var counterLength = appFileNameTemplate.CounterSuffix?.Length ?? 4;
            var fNumber = fileNumber.ToString().PadLeft(counterLength, '0');

            var imageSize = string.Empty;
            if (fileItem.IsExifImage
                && !string.IsNullOrEmpty(fileItem.Exif?.Width)
                && !string.IsNullOrEmpty(fileItem.Exif?.Height))
            {
                imageSize = string.Format("{0}x{1}", fileItem.Exif.Width, fileItem.Exif.Height);
            }
            else if (fileItem.Bitmap != null)
            {
                imageSize = string.Format("{0}x{1}", fileItem.Bitmap.Width, fileItem.Bitmap.Height);
            }

            var fileNameTemplate = new FileNameTemplateFactory(
                appFileNameTemplate.UseDateTimePart,
                appFileNameTemplate.UseSuffixDelimiter,
                appFileNameTemplate.UseCounterSuffix,
                appFileNameTemplate.UseImageFilePrefixPart,
                appFileNameTemplate.UseCameraName,
                appFileNameTemplate.UseSoftwareName,
                appFileNameTemplate.UseImageOrientation,
                appFileNameTemplate.UseImageSize,

                appFileNameTemplate.ImageFileNamePrefix,
                dateTime,
                appFileNameTemplate.SuffixDelimiter,
                fNumber,
                fileItem.Exif?.MakeName,
                fileItem.Exif?.ModelName,
                fileItem.Exif?.Software,
                fileItem.Exif?.Orientation,
                imageSize
            );

            var result = fileNameTemplate.Build();

            result = SanitizeFileName(result);
            if (string.IsNullOrEmpty(result))
                result = fileItem.OriginalNamePart;

            fileItem.UpdateName(result);

            if (fileItem.TargetFileName == fileItem.SourceFileName)
            {
                fileItem.Status = Constants.NO_CHANGES;
            }
            else
            {
                fileItem.SetDefaultStatus();
            }
        }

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

        private static bool IsReservedDeviceName(string name)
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

        #endregion

        #region Private methods

        /// <summary>
        /// Gets a number filled with leading zeros to match the specified total width.
        /// </summary>
        /// <param name="numToFill">The number to fill.</param>
        /// <param name="totalWidth">The total width of the resulting string.</param>
        /// <returns>The number filled with leading zeros.</returns>
        private string GetFilledByZeroNumber(int numToFill, int totalWidth)
        {
            return this.GetFilledNumber(numToFill, totalWidth, '0');
        }

        /// <summary>
        /// Gets a number filled with a specified character to match the specified total width.
        /// </summary>
        /// <param name="numToFill">The number to fill.</param>
        /// <param name="totalWidth">The total width of the resulting string.</param>
        /// <param name="character">The character to use for filling.</param>
        /// <returns>The number filled with the specified character.</returns>
        private string GetFilledNumber(int numToFill, int totalWidth, char character)
        {
            return numToFill.ToString().PadLeft(totalWidth, character);
        }

        /// <summary>
        /// Creates the EXIF date and time string based on the provided template and image file information.
        /// </summary>
        /// <param name="fnTemplate">The file name template.</param>
        /// <param name="imageFile">The image file information.</param>
        /// <returns>The EXIF date and time string.</returns>
        private string CreateExifDateTime(FileNameTemplateFactory fnTemplate, IProcessingFileInfo imageFile)
        {
            string dateTime = string.Empty;
            var fileItem = imageFile as ProcessingFileInfo;
            if (fileItem == null)
                return dateTime;

            if (fnTemplate.UseDateTimePart)
            {
                int year, month, day, hour, minute, second;

                if (!fileItem.IsExifImage)
                {
                    year = fileItem.CreatedOn.Year;
                    month = fileItem.CreatedOn.Month;
                    day = fileItem.CreatedOn.Day;
                    hour = fileItem.CreatedOn.Hour;
                    minute = fileItem.CreatedOn.Minute;
                    second = fileItem.CreatedOn.Second;
                }
                else
                {
                    DateTime photoCreatedDateTime;
                    // if EXIF exists but the OriginalDateTime is empty (default), fall back to filesystem times
                    photoCreatedDateTime = fileItem.Exif?.OriginalDateTime ?? default;
                    if (photoCreatedDateTime == default(DateTime))
                    {
                        photoCreatedDateTime = fileItem.CreatedOn;
                    }

                    year = photoCreatedDateTime.Year;
                    month = photoCreatedDateTime.Month;
                    day = photoCreatedDateTime.Day;
                    hour = photoCreatedDateTime.Hour;
                    minute = photoCreatedDateTime.Minute;
                    second = photoCreatedDateTime.Second;
                }
                switch (fnTemplate.DateTimePart)
                {
                    case "yyyymmdd":
                        dateTime = (year.ToString() + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2));
                        break;
                    case "yymmdd":
                        dateTime = (year.ToString().Substring(2, 2) + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2));
                        break;
                    case "yyyymm":
                        dateTime = (year.ToString() + GetFilledByZeroNumber(month, 2));
                        break;
                    case "yymm":
                        dateTime = (year.ToString().Substring(2, 2) + GetFilledByZeroNumber(month, 2));
                        break;
                    case "yyyymmdd hhmmss":
                        dateTime = (year.ToString() + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2) + " " + GetFilledByZeroNumber(hour, 2) + GetFilledByZeroNumber(minute, 2) + GetFilledByZeroNumber(second, 2));
                        break;
                    case "yyyymmdd hhmm":
                        dateTime = (year.ToString() + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2) + " " + GetFilledByZeroNumber(hour, 2) + GetFilledByZeroNumber(minute, 2));
                        break;
                    case "yymmdd hhmmss":
                        dateTime = (year.ToString().Substring(2, 2) + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2) + " " + GetFilledByZeroNumber(hour, 2) + GetFilledByZeroNumber(minute, 2) + GetFilledByZeroNumber(second, 2));
                        break;
                    case "yymmdd hhmm":
                        dateTime = (year.ToString().Substring(2, 2) + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2) + " " + GetFilledByZeroNumber(hour, 2) + GetFilledByZeroNumber(minute, 2));
                        break;
                    default:
                        dateTime = (year.ToString() + GetFilledByZeroNumber(month, 2) + GetFilledByZeroNumber(day, 2));
                        break;
                }
            }
            return dateTime;
        }

        #endregion

    }

}
