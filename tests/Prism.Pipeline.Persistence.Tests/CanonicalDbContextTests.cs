using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Tests;

public sealed class CanonicalDbContextTests
{
    private static CanonicalDbContext CreateContext()
    {
        DbContextOptions<CanonicalDbContext> options = new DbContextOptionsBuilder<CanonicalDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new CanonicalDbContext(options);
    }

    [Fact]
    public void CuMembers_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<CuMemberEntity> dbSet = context.CuMembers;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void CuAccounts_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<CuAccountEntity> dbSet = context.CuAccounts;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void CuLoans_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<CuLoanEntity> dbSet = context.CuLoans;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void CuTransactions_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<CuTransactionEntity> dbSet = context.CuTransactions;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void CuJointOwners_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<CuJointOwnerEntity> dbSet = context.CuJointOwners;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void IngestionBatches_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<IngestionBatchEntity> dbSet = context.IngestionBatches;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void CuRegistry_DbSet_IsAccessible()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();

        // Act
        DbSet<CuRegistryEntity> dbSet = context.CuRegistry;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public async Task SaveChangesAsync_CanSaveCuRegistry()
    {
        // Arrange
        CanonicalDbContext context = CreateContext();
        CuRegistryEntity entity = new CuRegistryEntity
        {
            CuId = "CU1",
            CuName = "Test Credit Union",
            SourceFileFormat = "json",
            OnboardingStatus = "Active"
        };

        // Act
        context.CuRegistry.Add(entity);
        await context.SaveChangesAsync();

        CuRegistryEntity? saved = await context.CuRegistry.FindAsync("CU1");

        // Assert
        saved.Should().NotBeNull();
        saved!.CuId.Should().Be("CU1");
        saved.CuName.Should().Be("Test Credit Union");
        saved.SourceFileFormat.Should().Be("json");
        saved.OnboardingStatus.Should().Be("Active");
    }
}
