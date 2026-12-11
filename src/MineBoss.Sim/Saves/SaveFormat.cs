namespace MineBoss.Sim;

/// <summary>Upgrades a payload from one save-format version to the next (ARC-07).</summary>
public delegate byte[] SaveMigration(byte[] payload);

/// <summary>
/// The save-format version this build writes, and the migrations that bring older payloads up to it.
/// CLAUDE.md rule 5: any change to saved state bumps <see cref="CurrentVersion"/> and adds a migration
/// from the previous version, keyed by the version it upgrades from.
/// </summary>
public sealed class SaveFormat
{
    public const int CurrentVersion = 1;

    private readonly IReadOnlyDictionary<int, SaveMigration> _migrations;

    public SaveFormat(int version, IReadOnlyDictionary<int, SaveMigration> migrations)
    {
        if (version < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Save-format versions start at 1.");
        }

        Version = version;
        _migrations = migrations;
    }

    /// <summary>What the game uses. No migrations yet: version 1 is the first format.</summary>
    public static SaveFormat Current { get; } = new(CurrentVersion, new Dictionary<int, SaveMigration>());

    public int Version { get; }

    /// <summary>Applies migrations one version at a time until the payload is at <see cref="Version"/>.</summary>
    internal byte[] Upgrade(int savedVersion, byte[] payload)
    {
        if (savedVersion > Version)
        {
            throw new SaveLoadException(
                $"This save was made by a newer version of Mine Boss (save format {savedVersion}; this version reads up to {Version}).");
        }

        for (int version = savedVersion; version < Version; version++)
        {
            if (version < 1 || !_migrations.TryGetValue(version, out SaveMigration? migrate))
            {
                throw new SaveLoadException(
                    $"Save format {savedVersion} is no longer supported: there is no upgrade from format {version} to {version + 1}.");
            }

            payload = migrate(payload);
        }

        return payload;
    }
}
