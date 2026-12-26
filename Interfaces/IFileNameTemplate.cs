namespace ExifFileRenamer
{
     /// <summary>
     /// Provides the settings used to compose a file name for an image.
     /// </summary>
    internal interface IFileNameTemplate
    {
        bool UseDateTimePart { get; }
        bool UseSuffixDelimiter { get; }
        bool UseCounterSuffix { get; }
        bool UseImageFilePrefixPart { get; }
        bool UseCameraName { get; }
        bool UseSoftwareName { get; }
        bool UseImageOrientation { get; }
        bool UseImageSize { get; }
        string ImageFileNamePrefix { get; }
        string DateTimePart { get; }
        string SuffixDelimiter { get; }
        string CounterSuffix { get; }
    }
}
