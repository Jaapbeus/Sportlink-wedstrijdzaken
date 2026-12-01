CREATE TABLE [dbo].[TeamKalenderRegio] (
    [ClubCode] NVARCHAR(20) NOT NULL,
    [TeamId] INT NOT NULL,
    [Seizoen] VARCHAR(9) NOT NULL,
    [Regio] VARCHAR(20) NOT NULL,
    CONSTRAINT [PK_TeamKalenderRegio] PRIMARY KEY ([ClubCode], [TeamId], [Seizoen]),
    CONSTRAINT [FK_TeamKalenderRegio_Teams] FOREIGN KEY ([TeamId]) REFERENCES [dbo].[Teams] ([TeamId]) ON DELETE CASCADE,
    CONSTRAINT [CK_TeamKalenderRegio_Regio] CHECK ([Regio] IN ('West','Oost','Noord','Zuid','Landelijk','LandelijkJeugd'))
);
GO
