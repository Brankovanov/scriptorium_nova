BEGIN TRANSACTION;
CREATE TABLE [Tags] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(30) NOT NULL,
    [NameNormalized] nvarchar(30) NOT NULL,
    [WorldId] int NOT NULL,
    CONSTRAINT [PK_Tags] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Tags_Id_WorldId] UNIQUE ([Id], [WorldId]),
    CONSTRAINT [FK_Tags_Worlds_WorldId] FOREIGN KEY ([WorldId]) REFERENCES [Worlds] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [EntryTags] (
    [EntryId] int NOT NULL,
    [TagId] int NOT NULL,
    [WorldId] int NOT NULL,
    CONSTRAINT [PK_EntryTags] PRIMARY KEY ([EntryId], [TagId]),
    CONSTRAINT [FK_EntryTags_Entries_EntryId] FOREIGN KEY ([EntryId]) REFERENCES [Entries] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_EntryTags_Tags_TagId_WorldId] FOREIGN KEY ([TagId], [WorldId]) REFERENCES [Tags] ([Id], [WorldId]) ON DELETE NO ACTION
);

CREATE INDEX [IX_EntryTags_TagId_WorldId] ON [EntryTags] ([TagId], [WorldId]);

CREATE UNIQUE INDEX [IX_Tags_WorldId_NameNormalized] ON [Tags] ([WorldId], [NameNormalized]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261217111846_AddTags', N'10.0.16');

COMMIT;
GO

