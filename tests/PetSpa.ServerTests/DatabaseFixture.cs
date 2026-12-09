using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using PetSpa.Modules.Auth;
using PetSpa.Modules.Billing;
using PetSpa.Modules.Booking;
using PetSpa.Modules.Customer;
using PetSpa.Modules.Operation;
using PetSpa.Modules.Resource;

// Áp dụng migration của sáu module và ghi tài khoản nhân viên mẫu; chạy một lần cho mỗi lần chạy test.
internal static class DatabaseFixture
{
    internal static async Task PrepareAsync(IServiceProvider services, NpgsqlConnection database, string password,
        CancellationToken cancellationToken)
    {
        if (await ScalarAsync(database, cancellationToken, """
            SELECT EXISTS (
              SELECT FROM information_schema.schemata
              WHERE schema_name IN ('petspa_auth','billing','booking','customer','operation','resource')
            )
            """) is true)
        {
            throw new InvalidOperationException("The server tests require a fresh PostgreSQL database without PetSpa schemas.");
        }

        await using var scope = services.CreateAsyncScope();
        var modules = new[] { typeof(CustomerModule), typeof(ResourceModule), typeof(BookingModule),
            typeof(BillingModule), typeof(OperationModule), typeof(AuthModule) };
        foreach (var module in modules)
        {
            var contextType = module.Assembly.GetTypes().Single(type => type.IsSubclassOf(typeof(DbContext)));
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);
            await context.Database.MigrateAsync(cancellationToken);
        }

        var hasher = new PasswordHasher<object>(Options.Create(
            new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 }));
        var legacyHash = hasher.HashPassword(new object(), password);
        await ScalarAsync(database, cancellationToken, """
            WITH profiles AS (
                INSERT INTO operation.staff (fullname, gender, email, phone, position, role, status)
                VALUES ('Admin', 'OTHER', 'admin@example.test', '0900000001', 'Admin', 'ADMIN', 'ACTIVE'),
                       ('Manager', 'OTHER', 'manager@example.test', '0900000002', 'Manager', 'MANAGER', 'ACTIVE'),
                       ('Receptionist', 'OTHER', 'desk@example.test', '0900000003', 'Desk', 'RECEPTIONIST', 'ACTIVE'),
                       ('Groomer', 'OTHER', 'staff@example.test', '0900000004', 'Groomer', 'STAFF', 'ACTIVE')
                RETURNING id, phone
            )
            INSERT INTO petspa_auth.accounts (login_phone, password_hash, staff_id, token_version)
            SELECT phone, $1, id, 0 FROM profiles
            """, legacyHash);
    }

    internal static async Task<object?> ScalarAsync(NpgsqlConnection database, CancellationToken cancellationToken, string sql,
        params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, database);
        foreach (var value in values)
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        return await command.ExecuteScalarAsync(cancellationToken);
    }

    internal static async Task ExpectConstraintAsync(NpgsqlConnection database, CancellationToken cancellationToken,
        string sqlState, string constraint, string sql, params object[] values)
    {
        try
        {
            await ScalarAsync(database, cancellationToken, sql, values);
        }
        catch (PostgresException error) when (error.SqlState == sqlState && error.ConstraintName == constraint)
        {
            return;
        }

        throw new InvalidOperationException($"PostgreSQL accepted a write that should violate {constraint}.");
    }
}
