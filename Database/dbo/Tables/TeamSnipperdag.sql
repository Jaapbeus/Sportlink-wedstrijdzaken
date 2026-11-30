-- Snipperdag per team en seizoen (#2032): is hij gebruikt. Er wordt niet bewaard wie het vakje zette (AVG).
-- Postgres: migratie 057.
CREATE TABLE [dbo].[TeamSnipperdag] (
    [ClubCode]    NVARCHAR(20) NOT NULL,      -- geen DEFAULT: clubnaam hoort niet in het schema (#598)
    [TeamId]      INT          NOT NULL,
    [Seizoen]     VARCHAR(9)   NOT NULL,
    [Gebruikt]    BIT          NOT NULL CONSTRAINT [DF_TeamSnipperdag_Gebruikt] DEFAULT 0,
    [GewijzigdOp] DATETIME2    NOT NULL CONSTRAINT [DF_TeamSnipperdag_GewijzigdOp] DEFAULT GETUTCDATE(), -- UTC
    CONSTRAINT [PK_TeamSnipperdag] PRIMARY KEY CLUSTERED ([ClubCode] ASC, [TeamId] ASC, [Seizoen] ASC),
    CONSTRAINT [FK_TeamSnipperdag_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams] ([TeamId]) ON DELETE CASCADE
);
GO
