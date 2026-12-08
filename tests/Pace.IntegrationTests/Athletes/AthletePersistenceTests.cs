using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pace.Infrastructure.Persistence;
using Pace.IntegrationTests.Infrastructure;
namespace Pace.IntegrationTests.Athletes;

[Collection(PostgresCollection.Name)]
public sealed class AthletePersistenceTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("height_cm", "82.500", "ck_athletes_height")]
    [InlineData("height_cm", "79.99", "ck_athletes_height")]
    [InlineData("weight_kg", "70.000", "ck_athletes_weight")]
    [InlineData("weight_kg", "350.01", "ck_athletes_weight")]
    [InlineData("username", "'UPPER'", "ck_athletes_username")]
    [InlineData("username", "'admin'", "ck_athletes_reserved_username")]
    [InlineData("preferred_distance_unit", "'Yards'", "ck_athletes_distance_unit")]
    public async Task Direct_writes_reject_invalid_values_without_rounding(string column,string expression,string constraint)
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);
        await using var connection=new NpgsqlConnection(postgres.ConnectionString);await connection.OpenAsync(ct);
        // Column/expression are fixed InlineData constants, never user input.
        var values=new Dictionary<string,string>{{"username","@name"},{"height_cm","NULL"},{"weight_kg","NULL"},{"preferred_distance_unit","'Kilometers'"}};
        values[column]=expression;
        await using var insert=new NpgsqlCommand($"INSERT INTO athletes.athletes (id,identity_id,username,display_name,height_cm,weight_kg,preferred_distance_unit,created_at_utc,updated_at_utc,version) VALUES (@id,@owner,{values["username"]},'Runner',{values["height_cm"]},{values["weight_kg"]},{values["preferred_distance_unit"]},now(),now(),@version)",connection);
        insert.Parameters.AddWithValue("id",Guid.NewGuid());insert.Parameters.AddWithValue("owner",owner.IdentityId);insert.Parameters.AddWithValue("name","a"+Guid.NewGuid().ToString("N")[..20]);insert.Parameters.AddWithValue("version",Guid.NewGuid());
        var error=await Assert.ThrowsAsync<PostgresException>(()=>insert.ExecuteNonQueryAsync(ct));Assert.Equal("23514",error.SqlState);Assert.Equal(constraint,error.ConstraintName);
    }
    [Fact]
    public async Task Mapping_preserves_unconstrained_numeric_version_and_unique_indexes()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        _=await AthleteTestData.RegisterAsync(factory,true,ct);await using var scope=factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PaceDbContext>();
        Assert.False(db.Database.HasPendingModelChanges());Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));
        var entity=db.Model.FindEntityType(typeof(Pace.Domain.Athletes.Athlete))!;
        Assert.Equal("numeric",entity.FindProperty("HeightCm")!.GetColumnType());Assert.Null(entity.FindProperty("HeightCm")!.GetScale());Assert.True(entity.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Equal(2,entity.GetIndexes().Count(x=>x.IsUnique));Assert.Equal(DeleteBehavior.Restrict,Assert.Single(entity.GetForeignKeys()).DeleteBehavior);
    }
    [Fact]
    public async Task Existing_profile_prevents_owner_deletion_and_missing_owner_is_rejected()
    {
        var ct=TestContext.Current.CancellationToken;using var factory=new PaceApiFactory(postgres.ConnectionString);
        var owner=await AthleteTestData.RegisterAsync(factory,true,ct);
        await using var scope=factory.Services.CreateAsyncScope();var repo=scope.ServiceProvider.GetRequiredService<Pace.Application.Athletes.IAthleteRepository>();
        var athlete=Pace.Domain.Athletes.Athlete.CreateProfile(owner.IdentityId,"a"+Guid.NewGuid().ToString("N")[..20],"Runner",null,null,Pace.Domain.Athletes.DistanceUnit.Kilometers,DateTime.UtcNow);
        Assert.True((await repo.CreateAsync(athlete,ct)).IsSuccess);
        await using var connection=new NpgsqlConnection(postgres.ConnectionString);await connection.OpenAsync(ct);
        await using(var unlink=new NpgsqlCommand("DELETE FROM identity.external_identities WHERE user_id=@owner",connection))
        {unlink.Parameters.AddWithValue("owner",owner.IdentityId);await unlink.ExecuteNonQueryAsync(ct);}
        await using var delete=new NpgsqlCommand("DELETE FROM identity.users WHERE id=@owner",connection);delete.Parameters.AddWithValue("owner",owner.IdentityId);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>delete.ExecuteNonQueryAsync(ct));Assert.Equal("23001",error.SqlState);Assert.Equal("FK_athletes_users_identity_id",error.ConstraintName);
        // Create a valid aggregate with a nonexistent identity: FK is enforced independently of Application eligibility.
        var orphan=Pace.Domain.Athletes.Athlete.CreateProfile(Guid.NewGuid(),"a"+Guid.NewGuid().ToString("N")[..20],"Runner",null,null,Pace.Domain.Athletes.DistanceUnit.Kilometers,DateTime.UtcNow);
        var failure=await Assert.ThrowsAsync<DbUpdateException>(()=>repo.CreateAsync(orphan,ct));Assert.Equal("23503",Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

}
