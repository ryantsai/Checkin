IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    IF SCHEMA_ID(N'attendance') IS NULL EXEC(N'CREATE SCHEMA [attendance];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    CREATE TABLE [attendance].[AttendanceAdjustments] (
        [Id] uniqueidentifier NOT NULL,
        [TargetId] uniqueidentifier NOT NULL,
        [AdjustmentType] nvarchar(64) NOT NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [CreatedBy] nvarchar(256) NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AttendanceAdjustments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    CREATE TABLE [attendance].[RawScanEvents] (
        [Id] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [TerminalId] uniqueidentifier NOT NULL,
        [TerminalSequence] bigint NOT NULL,
        [CardIdentifier] nvarchar(128) NOT NULL,
        [EventType] int NOT NULL,
        [OccurredAt] datetimeoffset NOT NULL,
        [DeviceUtcOffsetMinutes] smallint NOT NULL,
        [ReceivedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_RawScanEvents] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    CREATE INDEX [IX_AttendanceAdjustments_TargetId] ON [attendance].[AttendanceAdjustments] ([TargetId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    CREATE INDEX [IX_RawScanEvents_SiteId_OccurredAt] ON [attendance].[RawScanEvents] ([SiteId], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RawScanEvents_TerminalId_TerminalSequence] ON [attendance].[RawScanEvents] ([TerminalId], [TerminalSequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809141326_InitialAttendanceSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260809141326_InitialAttendanceSchema', N'10.0.10');
END;

COMMIT;
GO
