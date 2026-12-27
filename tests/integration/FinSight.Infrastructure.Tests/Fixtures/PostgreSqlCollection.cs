
using Xunit;

namespace FinSight.Infrastructure.Tests.Fixtures;

[CollectionDefinition(
    "PostgreSQL",
    DisableParallelization = true)]
public sealed class PostgreSqlCollection
    : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL";
}
