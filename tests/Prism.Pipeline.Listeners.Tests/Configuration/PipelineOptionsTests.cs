using Prism.Pipeline.Listeners.Configuration;

namespace Prism.Pipeline.Listeners.Tests.Configuration;

public sealed class PipelineOptionsTests
{
    [Fact]
    public void SectionName_IsPipeline()
    {
        // Arrange / Act / Assert
        PipelineOptions.SectionName.Should().Be("Pipeline");
    }

    [Fact]
    public void ActiveCuIds_DefaultIsEmptyList()
    {
        // Arrange
        PipelineOptions options = new PipelineOptions();

        // Act / Assert
        options.ActiveCuIds.Should().NotBeNull();
        options.ActiveCuIds.Should().BeEmpty();
    }

    [Fact]
    public void PollIntervalMs_DefaultIs30000()
    {
        // Arrange
        PipelineOptions options = new PipelineOptions();

        // Act / Assert
        options.PollIntervalMs.Should().Be(30_000);
    }

    [Fact]
    public void BatchAbortThresholdPercent_DefaultIs20()
    {
        // Arrange
        PipelineOptions options = new PipelineOptions();

        // Act / Assert
        options.BatchAbortThresholdPercent.Should().Be(20.0);
    }

    [Fact]
    public void Properties_CanBeSetViaInit()
    {
        // Arrange
        List<string> cuIds = new List<string> { "CU1", "CU2" };

        // Act
        PipelineOptions options = new PipelineOptions
        {
            ActiveCuIds = cuIds,
            PollIntervalMs = 5_000,
            BatchAbortThresholdPercent = 50.0
        };

        // Assert
        options.ActiveCuIds.Should().BeEquivalentTo(cuIds);
        options.PollIntervalMs.Should().Be(5_000);
        options.BatchAbortThresholdPercent.Should().Be(50.0);
    }
}
