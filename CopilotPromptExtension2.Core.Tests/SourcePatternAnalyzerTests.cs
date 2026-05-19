using CopilotPromptExtension2.Core;
using System;
using System.IO;
using Xunit;

namespace CopilotPromptExtension2.Core.Tests
{
    public sealed class SourcePatternAnalyzerTests : IDisposable
    {
        private readonly string tempDirectory;

        public SourcePatternAnalyzerTests()
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "CopilotPromptExtension2.Core.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
        }

        [Fact]
        public void Analyze_DetectsCommonDomainPatterns()
        {
            var filePath = Path.Combine(tempDirectory, "OrdersController.cs");
            File.WriteAllText(filePath,
@"using System.Threading.Tasks;
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderRequestor requestor;

    public OrdersController(IOrderRequestor requestor)
    {
        this.requestor = requestor;
    }

    public async Task<OrderResponse> GetAsync()
    {
        return await requestor.GetAsync();
    }
}
public sealed class OrderResponse { }
public interface IOrderRequestor { Task<OrderResponse> GetAsync(); }
public abstract class ControllerBase { }");

            var snapshot = new ProjectContextSnapshot(Path.Combine(tempDirectory, "Sample.sln"));
            var project = new ProjectContextInfo("Sample.Api");
            project.Items.Add(new ProjectItemContextInfo("OrdersController.cs", "File", 0, filePath));
            snapshot.Projects.Add(project);

            var result = new SourcePatternAnalyzer().Analyze(snapshot);

            Assert.Contains("OrdersController", result.Controllers);
            Assert.Contains("OrderResponse", result.Models);
            Assert.Contains("OrdersController.GetAsync", result.AsyncMethods);
            Assert.Contains("OrdersController -> IOrderRequestor", result.ConstructorDependencies);
            Assert.Contains("OrdersController : ControllerBase", result.BaseTypes);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, true);
            }
        }
    }
}
