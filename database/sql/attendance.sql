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
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[attendance].[RawScanEvents]') AND [c].[name] = N'EventType');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [attendance].[RawScanEvents] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [attendance].[RawScanEvents] ALTER COLUMN [EventType] nvarchar(64) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[AuditEntries] (
        [Id] uniqueidentifier NOT NULL,
        [ActorId] nvarchar(256) NOT NULL,
        [Action] nvarchar(128) NOT NULL,
        [EntityType] nvarchar(128) NOT NULL,
        [EntityId] uniqueidentifier NOT NULL,
        [Reason] nvarchar(1000) NULL,
        [DataJson] nvarchar(4000) NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AuditEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[Employees] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeNumber] nvarchar(64) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        [UpdatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Employees] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[Sites] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [TimeZoneId] nvarchar(128) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        [UpdatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Sites] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[AttendanceExceptions] (
        [Id] uniqueidentifier NOT NULL,
        [RawScanEventId] uniqueidentifier NULL,
        [EmployeeId] uniqueidentifier NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [Code] nvarchar(64) NOT NULL,
        [Details] nvarchar(1000) NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        [IsResolved] bit NOT NULL,
        CONSTRAINT [PK_AttendanceExceptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AttendanceExceptions_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [attendance].[Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceExceptions_RawScanEvents_RawScanEventId] FOREIGN KEY ([RawScanEventId]) REFERENCES [attendance].[RawScanEvents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceExceptions_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[AttendancePolicies] (
        [Id] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [Version] int NOT NULL,
        [Mode] nvarchar(32) NOT NULL,
        [DuplicateWindow] time NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AttendancePolicies] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AttendancePolicies_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[CardAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [CardIdentifier] nvarchar(128) NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [EffectiveFromUtc] datetimeoffset NOT NULL,
        [EffectiveToUtc] datetimeoffset NULL,
        [AssignedBy] nvarchar(256) NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_CardAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CardAssignments_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [attendance].[Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CardAssignments_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[EmployeeSiteAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [EffectiveFromUtc] datetimeoffset NOT NULL,
        [EffectiveToUtc] datetimeoffset NULL,
        CONSTRAINT [PK_EmployeeSiteAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_EmployeeSiteAssignments_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [attendance].[Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EmployeeSiteAssignments_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[ManualAttendanceEntries] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [Action] nvarchar(32) NOT NULL,
        [OccurredAt] datetimeoffset NOT NULL,
        [Source] nvarchar(32) NOT NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [CreatedBy] nvarchar(256) NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_ManualAttendanceEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ManualAttendanceEntries_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [attendance].[Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ManualAttendanceEntries_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[Terminals] (
        [Id] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL,
        [CredentialState] nvarchar(32) NOT NULL,
        [LastAcceptedSequence] bigint NOT NULL,
        [LastSeenAtUtc] datetimeoffset NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        [UpdatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Terminals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Terminals_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[AttendanceSessions] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [SiteId] uniqueidentifier NOT NULL,
        [StartUtc] datetimeoffset NOT NULL,
        [EndUtc] datetimeoffset NULL,
        [Status] nvarchar(32) NOT NULL,
        [ExceptionCode] nvarchar(64) NULL,
        [PolicyId] uniqueidentifier NOT NULL,
        [PolicyVersion] int NOT NULL,
        [CalculatedAtUtc] datetimeoffset NOT NULL,
        [Source] nvarchar(32) NOT NULL,
        CONSTRAINT [PK_AttendanceSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AttendanceSessions_AttendancePolicies_PolicyId] FOREIGN KEY ([PolicyId]) REFERENCES [attendance].[AttendancePolicies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceSessions_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [attendance].[Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceSessions_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[RosterChanges] (
        [Sequence] bigint NOT NULL IDENTITY,
        [SiteId] uniqueidentifier NOT NULL,
        [AssignmentId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(32) NOT NULL,
        [ChangedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_RosterChanges] PRIMARY KEY ([Sequence]),
        CONSTRAINT [FK_RosterChanges_CardAssignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [attendance].[CardAssignments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RosterChanges_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[TerminalCredentials] (
        [Id] uniqueidentifier NOT NULL,
        [TerminalId] uniqueidentifier NOT NULL,
        [CredentialHash] nvarchar(256) NOT NULL,
        [State] nvarchar(32) NOT NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        [RevokedAtUtc] datetimeoffset NULL,
        CONSTRAINT [PK_TerminalCredentials] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TerminalCredentials_Terminals_TerminalId] FOREIGN KEY ([TerminalId]) REFERENCES [attendance].[Terminals] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE TABLE [attendance].[AttendanceSessionEvents] (
        [Id] uniqueidentifier NOT NULL,
        [SessionId] uniqueidentifier NOT NULL,
        [RawScanEventId] uniqueidentifier NULL,
        [ManualEntryId] uniqueidentifier NULL,
        [CreatedAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AttendanceSessionEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AttendanceSessionEvents_AttendanceSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [attendance].[AttendanceSessions] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AttendanceSessionEvents_ManualAttendanceEntries_ManualEntryId] FOREIGN KEY ([ManualEntryId]) REFERENCES [attendance].[ManualAttendanceEntries] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceSessionEvents_RawScanEvents_RawScanEventId] FOREIGN KEY ([RawScanEventId]) REFERENCES [attendance].[RawScanEvents] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceExceptions_EmployeeId] ON [attendance].[AttendanceExceptions] ([EmployeeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceExceptions_RawScanEventId] ON [attendance].[AttendanceExceptions] ([RawScanEventId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceExceptions_SiteId_IsResolved_CreatedAtUtc] ON [attendance].[AttendanceExceptions] ([SiteId], [IsResolved], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AttendancePolicies_SiteId_Version] ON [attendance].[AttendancePolicies] ([SiteId], [Version]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AttendanceSessionEvents_ManualEntryId] ON [attendance].[AttendanceSessionEvents] ([ManualEntryId]) WHERE [ManualEntryId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AttendanceSessionEvents_RawScanEventId] ON [attendance].[AttendanceSessionEvents] ([RawScanEventId]) WHERE [RawScanEventId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceSessionEvents_SessionId] ON [attendance].[AttendanceSessionEvents] ([SessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceSessions_EmployeeId_SiteId_StartUtc] ON [attendance].[AttendanceSessions] ([EmployeeId], [SiteId], [StartUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_AttendanceSessions_EmployeeId_SiteId_Status] ON [attendance].[AttendanceSessions] ([EmployeeId], [SiteId], [Status]) WHERE [Status] = ''Open''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceSessions_PolicyId] ON [attendance].[AttendanceSessions] ([PolicyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AttendanceSessions_SiteId] ON [attendance].[AttendanceSessions] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_AuditEntries_EntityType_EntityId_CreatedAtUtc] ON [attendance].[AuditEntries] ([EntityType], [EntityId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_CardAssignments_CardIdentifier_EffectiveFromUtc] ON [attendance].[CardAssignments] ([CardIdentifier], [EffectiveFromUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_CardAssignments_EmployeeId_SiteId_EffectiveFromUtc] ON [attendance].[CardAssignments] ([EmployeeId], [SiteId], [EffectiveFromUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_CardAssignments_SiteId] ON [attendance].[CardAssignments] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Employees_EmployeeNumber] ON [attendance].[Employees] ([EmployeeNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_EmployeeSiteAssignments_EmployeeId_SiteId_EffectiveFromUtc] ON [attendance].[EmployeeSiteAssignments] ([EmployeeId], [SiteId], [EffectiveFromUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_EmployeeSiteAssignments_SiteId] ON [attendance].[EmployeeSiteAssignments] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_ManualAttendanceEntries_EmployeeId_SiteId_OccurredAt] ON [attendance].[ManualAttendanceEntries] ([EmployeeId], [SiteId], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_ManualAttendanceEntries_SiteId] ON [attendance].[ManualAttendanceEntries] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_RosterChanges_AssignmentId] ON [attendance].[RosterChanges] ([AssignmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_RosterChanges_SiteId_Sequence] ON [attendance].[RosterChanges] ([SiteId], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Sites_Name] ON [attendance].[Sites] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TerminalCredentials_CredentialHash] ON [attendance].[TerminalCredentials] ([CredentialHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE INDEX [IX_TerminalCredentials_TerminalId] ON [attendance].[TerminalCredentials] ([TerminalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Terminals_SiteId_Name] ON [attendance].[Terminals] ([SiteId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    ALTER TABLE [attendance].[RawScanEvents] ADD CONSTRAINT [FK_RawScanEvents_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [attendance].[Sites] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    ALTER TABLE [attendance].[RawScanEvents] ADD CONSTRAINT [FK_RawScanEvents_Terminals_TerminalId] FOREIGN KEY ([TerminalId]) REFERENCES [attendance].[Terminals] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809152715_CentralAttendanceMvp'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260809152715_CentralAttendanceMvp', N'10.0.10');
END;

COMMIT;
GO
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809153116_ProjectionWorkQueue'
)
BEGIN
    CREATE TABLE [attendance].[AttendanceProjectionWorkItems] (
        [RawScanEventId] uniqueidentifier NOT NULL,
        [Status] nvarchar(32) NOT NULL,
        [AttemptCount] int NOT NULL,
        [LastErrorCode] nvarchar(128) NULL,
        [QueuedAtUtc] datetimeoffset NOT NULL,
        [ProcessedAtUtc] datetimeoffset NULL,
        [LastAttemptAtUtc] datetimeoffset NULL,
        CONSTRAINT [PK_AttendanceProjectionWorkItems] PRIMARY KEY ([RawScanEventId]),
        CONSTRAINT [FK_AttendanceProjectionWorkItems_RawScanEvents_RawScanEventId] FOREIGN KEY ([RawScanEventId]) REFERENCES [attendance].[RawScanEvents] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809153116_ProjectionWorkQueue'
)
BEGIN
    CREATE INDEX [IX_AttendanceProjectionWorkItems_Status_QueuedAtUtc] ON [attendance].[AttendanceProjectionWorkItems] ([Status], [QueuedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809153116_ProjectionWorkQueue'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260809153116_ProjectionWorkQueue', N'10.0.10');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260809162610_CentralPolicyCorrectionsProjectionDurability'
)
BEGIN
    ALTER TABLE [attendance].[AttendanceProjectionWorkItems] ADD [LeaseExpiresAtUtc] datetimeoffset NULL;
    ALTER TABLE [attendance].[AttendanceProjectionWorkItems] ADD [LeaseId] uniqueidentifier NULL;
    ALTER TABLE [attendance].[AttendanceProjectionWorkItems] ADD [NextAttemptAtUtc] datetimeoffset NOT NULL DEFAULT '0001-01-01T00:00:00.0000000+00:00';
    ALTER TABLE [attendance].[AttendancePolicies] ADD [ActivatedAtUtc] datetimeoffset NULL;
    ALTER TABLE [attendance].[AttendancePolicies] ADD [ActivatedBy] nvarchar(256) NULL;
    ALTER TABLE [attendance].[AttendanceAdjustments] ADD [PayloadJson] nvarchar(4000) NULL;
    ALTER TABLE [attendance].[AttendanceAdjustments] ADD [ReversesAdjustmentId] uniqueidentifier NULL;
    ALTER TABLE [attendance].[AttendanceAdjustments] ADD [SupersedesAdjustmentId] uniqueidentifier NULL;
    ALTER TABLE [attendance].[AttendanceAdjustments] ADD [TargetType] nvarchar(128) NOT NULL DEFAULT N'';
    CREATE INDEX [IX_AttendanceAdjustments_TargetType_TargetId_CreatedAtUtc] ON [attendance].[AttendanceAdjustments] ([TargetType], [TargetId], [CreatedAtUtc]);
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260809162610_CentralPolicyCorrectionsProjectionDurability', N'10.0.10');
END;
COMMIT;
GO
