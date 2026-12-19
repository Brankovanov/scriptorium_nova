namespace Scriptorium_Nova.Web.Common;

public static class EntityValidation
{
    public static class EntryType
    {
        public const int NameMinLength = 3;
        public const int NameMaxLength = 40;
        public const int DescriptionMaxLength = 300;
    }

    public static class Entry
    {
        public const int NameMinLength = 3;
        public const int NameMaxLength = 40;
        public const int SummaryMinLength = 10;
        public const int SummaryMaxLength = 200;
        public const int DetailsMaxLength = 4000;
    }

    public static class EntryRevision
    {
        public const int ChangeNoteMaxLength = 300;
    }

    public static class RelationshipType
    {
        public const int NameMinLength = 3;
        public const int NameMaxLength = 40;
        public const int InverseNameMaxLength = 40;
    }

    public static class Tag
    {
        public const int NameMaxLength = 30;
        public const int MaxTagsPerEntry = 10;
        public const int InputMaxLength = 512;
    }

    public static class Note
    {
        public const int TitleMinLength = 3;
        public const int TitleMaxLength = 40;
        public const int TextMinLength = 10;
        public const int TextMaxLength = 2000;
        public const int MaxNotesPerEntry = 20;
    }

    public static class Comment
    {
        public const int TextMaxLength = 2000;
    }

    public static class CustomAttribute
    {
        public const int ValueMaxLength = 2000;
    }

    public static class EntryMedia
    {
        public const long MaxUploadBytes = 10 * 1024 * 1024;
        public const int ThumbnailWidth = 320;
        public const int ThumbnailHeight = 240;
        public const int OriginalFileNameMaxLength = 255;
        public const int StoredFileNameMaxLength = 64;
        public const int ContentTypeMaxLength = 32;
    }

    public static class User
    {
        public const int DisplayNameMinLength = 2;
        public const int DisplayNameMaxLength = 40;
    }

    public static class World
    {
        public const int NameMinLength = 3;
        public const int NameMaxLength = 60;
        public const int DescriptionMaxLength = 500;
        public const int SlugMaxLength = 100;
        public const int ShareTokenMaxLength = 64;
        public const int AllowedOriginsMaxLength = 2000;
    }
}