using System.Text.Json;
using Gravityless.Core.Services;

namespace Gravityless.Core.Tests;

public class JsonStateStoreTests
{
    [Fact]
    public void ParallelWrites_SamePath_DoNotCollide()
    {
        var path = Path.Combine(Path.GetTempPath(), "gravityless-test-" + Guid.NewGuid().ToString("N"), "state.json");
        try
        {
            Parallel.For(0, 32, i =>
            {
                JsonStateStore.Write(path, new List<int> { i });
            });

            var final = JsonSerializer.Deserialize<List<int>>(File.ReadAllText(path));
            Assert.NotNull(final);
            Assert.Single(final);
        }
        finally
        {
            var dir = Path.GetDirectoryName(path);
            if (dir != null && Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
