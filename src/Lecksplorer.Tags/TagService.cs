using TagLib;
using File = System.IO.File;
using Lecksplorer.Core.Models;
using Lecksplorer.Core.Settings;

namespace Lecksplorer.Tags;

public sealed record TagWriteOptions(
    bool WriteBpm,
    bool WriteKey,
    bool UpdateCommonTags,
    CommentMode CommentMode,
    bool UpdateInitialKeyTag,
    bool UpdateTbpmTag,
    Id3VersionChoice Id3Version,
    bool UpdateReadOnly,
    bool RetainFileDate);

public static class TagService
{
    private static readonly object Id3VersionLock = new();

    public static TagInfo Read(string path)
    {
        using var file = TagLib.File.Create(path);
        var tag = file.Tag;
        var info = new TagInfo
        {
            Artist = tag.FirstPerformer ?? tag.FirstAlbumArtist ?? string.Empty,
            Title = tag.Title ?? string.Empty,
            Album = tag.Album ?? string.Empty,
            Genre = tag.FirstGenre ?? string.Empty,
            Year = tag.Year,
            Comment = tag.Comment ?? string.Empty,
            Duration = file.Properties?.Duration ?? TimeSpan.Zero,
            Bpm = tag.BeatsPerMinute > 0 ? tag.BeatsPerMinute : null,
            Key = tag.InitialKey ?? string.Empty,
            Bitrate = file.Properties?.AudioBitrate ?? 0,
            SampleRate = file.Properties?.AudioSampleRate ?? 0,
            Channels = file.Properties?.AudioChannels ?? 0,
            Codec = file.Properties?.Description ?? file.MimeType ?? string.Empty,
            TagTypes = file.TagTypes.ToString(),
            Cover = tag.Pictures.FirstOrDefault()?.Data?.Data
        };

        if (string.IsNullOrWhiteSpace(info.Key) && file.GetTag(TagTypes.Xiph) is TagLib.Ogg.XiphComment xiph)
            info.Key = xiph.GetField("INITIALKEY").FirstOrDefault() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(info.Key) && file.GetTag(TagTypes.Ape) is TagLib.Ape.Tag ape)
            info.Key = ape.GetItem("INITIALKEY")?.ToString() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(info.Key) && file.GetTag(TagTypes.Asf) is TagLib.Asf.Tag asf)
            info.Key = asf.GetDescriptorString("WM/InitialKey") ?? string.Empty;
        if (info.Bpm is null && file.GetTag(TagTypes.Asf) is TagLib.Asf.Tag asf2)
        {
            var text = asf2.GetDescriptorString("WM/BeatsPerMinute");
            if (double.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var bpm))
                info.Bpm = bpm;
        }

        return info;
    }

    /// <summary>Writes BPM and/or key without touching other tags. Restores attributes and timestamps.</summary>
    public static void Write(string path, double? bpm, string? key, TagWriteOptions options)
    {
        if (bpm is null && string.IsNullOrWhiteSpace(key)) return;

        var attributes = File.GetAttributes(path);
        var wasReadOnly = attributes.HasFlag(FileAttributes.ReadOnly);
        if (wasReadOnly && !options.UpdateReadOnly)
            throw new UnauthorizedAccessException("The file is read-only. Enable read-only tag updates in Settings.");

        var creation = File.GetCreationTimeUtc(path);
        var lastWrite = File.GetLastWriteTimeUtc(path);
        var lastAccess = File.GetLastAccessTimeUtc(path);

        if (wasReadOnly) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);

        try
        {
            using var file = TagLib.File.Create(path);
            var tag = file.Tag;

            if (options.WriteBpm && bpm is > 0 && options.UpdateTbpmTag)
                tag.BeatsPerMinute = (uint)Math.Round(bpm.Value);

            if (options.WriteKey && !string.IsNullOrWhiteSpace(key) && options.UpdateInitialKeyTag)
            {
                tag.InitialKey = key;
                if (file.GetTag(TagTypes.Xiph) is TagLib.Ogg.XiphComment xiph)
                    xiph.SetField("INITIALKEY", new[] { key });
                if (file.GetTag(TagTypes.Ape) is TagLib.Ape.Tag ape)
                    ape.SetValue("INITIALKEY", key);
                if (file.GetTag(TagTypes.Asf) is TagLib.Asf.Tag asf)
                    asf.SetDescriptorString(key, "WM/InitialKey");
            }

            if (options.UpdateCommonTags && options.CommentMode != CommentMode.None &&
                !string.IsNullOrWhiteSpace(key))
            {
                var current = tag.Comment ?? string.Empty;
                if (options.CommentMode == CommentMode.Overwrite)
                {
                    tag.Comment = key;
                }
                else if (!current.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    tag.Comment = string.IsNullOrWhiteSpace(current) ? key : key + " " + current;
                }
            }

            lock (Id3VersionLock)
            {
                if (options.Id3Version != Id3VersionChoice.Auto)
                {
                    TagLib.Id3v2.Tag.DefaultVersion = options.Id3Version == Id3VersionChoice.V24 ? (byte)4 : (byte)3;
                    TagLib.Id3v2.Tag.ForceDefaultVersion = true;
                }
                else
                {
                    TagLib.Id3v2.Tag.ForceDefaultVersion = false;
                }
                file.Save();
            }
        }
        finally
        {
            try { File.SetAttributes(path, attributes); } catch { }
            if (options.RetainFileDate)
            {
                try
                {
                    File.SetCreationTimeUtc(path, creation);
                    File.SetLastWriteTimeUtc(path, lastWrite);
                    File.SetLastAccessTimeUtc(path, lastAccess);
                }
                catch { }
            }
        }
    }
}
