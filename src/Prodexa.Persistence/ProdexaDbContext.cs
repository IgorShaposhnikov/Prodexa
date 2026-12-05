using Microsoft.EntityFrameworkCore;
using Prodexa.Core.Importing;
using Prodexa.Core.Production;
using Prodexa.Core.Materials;
using Prodexa.Core.Resources;
using Prodexa.Core.Objects;
using Prodexa.Persistence.Converters;

namespace Prodexa.Persistence;

/// <summary>
/// Provides relational access to the production records stored in PostgreSQL.
/// </summary>
public sealed class ProdexaDbContext : DbContext
{
    /// <summary>
    /// Creates a context using options supplied by the application.
    /// </summary>
    public ProdexaDbContext(DbContextOptions<ProdexaDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// Stable production task identifiers.
    /// </summary>
    public DbSet<PlanTask> PlanTasks { get; set; } = null!;

    /// <summary>
    /// Versioned production plans.
    /// </summary>
    public DbSet<PlanTaskRevision> PlanTaskRevisions { get; set; } = null!;

    /// <summary>
    /// Production executions tied to their planning revisions.
    /// </summary>
    public DbSet<Execution> Executions { get; set; } = null!;

    /// <summary>
    /// Stable identifiers of equipment positions.
    /// </summary>
    public DbSet<Equipment> Equipment { get; set; } = null!;

    /// <summary>
    /// Recorded downtime events.
    /// </summary>
    public DbSet<Downtime> Downtimes { get; set; } = null!;

    /// <summary>
    /// Stable material definitions referenced by production lots.
    /// </summary>
    public DbSet<MaterialDefinition> MaterialDefinitions { get; set; } = null!;

    /// <summary>
    /// Physical or logical lots used by production events.
    /// </summary>
    public DbSet<MaterialLot> MaterialLots { get; set; } = null!;

    /// <summary>
    /// Accepted output, rejected output, consumption and returns.
    /// </summary>
    public DbSet<MaterialMovement> MaterialMovements { get; set; } = null!;

    /// <summary>
    /// Versioned product and input material descriptions used by consumption norms.
    /// </summary>
    public DbSet<MaterialDefinitionVersion> MaterialDefinitionVersions { get; set; } = null!;

    /// <summary>
    /// Versioned material consumption standards.
    /// </summary>
    public DbSet<ConsumptionNorm> ConsumptionNorms { get; set; } = null!;

    /// <summary>
    /// Norm versions explicitly assigned to production task revisions.
    /// </summary>
    public DbSet<PlanTaskNorm> PlanTaskNorms { get; set; } = null!;

    /// <summary>
    /// Source revisions used for idempotent imports and record provenance.
    /// </summary>
    public DbSet<SourceRecord> SourceRecords { get; set; } = null!;

    /// <summary>
    /// Dataset associations of accepted source revisions.
    /// </summary>
    public DbSet<DatasetMembership> DatasetMemberships { get; set; } = null!;

    /// <summary>
    /// Reusable CSV mapping profiles saved by clients.
    /// </summary>
    public DbSet<CsvMappingProfile> CsvMappingProfiles { get; set; } = null!;

    /// <summary>
    /// Defines a production object category independently of an industry-specific C# class.
    /// </summary>
    public DbSet<ObjectType> ObjectTypes { get; set; } = null!;

    /// <summary>
    /// Defines the meaning and direction of a production relationship.
    /// </summary>
    public DbSet<RelationType> RelationTypes { get; set; } = null!;

    /// <summary>
    /// Defines a parameter's value kind and optional unit of measurement.
    /// </summary>
    public DbSet<ParameterDefinition> ParameterDefinitions { get; set; } = null!;

    /// <summary>
    /// Identifies a production object with a data-defined type and optional canonical relational reference.
    /// </summary>
    public DbSet<ProductionObject> ProductionObjects { get; set; } = null!;

    /// <summary>
    /// Records a directed, typed link between two stable production objects.
    /// </summary>
    public DbSet<ObjectRelation> ObjectRelations { get; set; } = null!;

    /// <summary>
    /// Records a typed observation at a particular time without overwriting previous values.
    /// </summary>
    public DbSet<ObjectParameter> ObjectParameters { get; set; } = null!;

    /// <summary>
    /// Explicit external identities for canonical production objects.
    /// </summary>
    public DbSet<ObjectAlias> ObjectAliases { get; set; } = null!;

    /// <summary>
    /// Explicitly registered source namespaces.
    /// </summary>
    public DbSet<ImportSource> ImportSources { get; set; } = null!;

    /// <summary>
    /// CSV import execution history.
    /// </summary>
    public DbSet<CsvImportRun> CsvImportRuns { get; set; } = null!;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // PostgreSQL timestamptz stores instants, not the original source offsets.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProdexaDbContext).Assembly);
    }
}
