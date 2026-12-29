using System.Net.Sockets;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Api.Composition;
using PetSpa.SharedKernel.Http;

namespace PetSpa.ServerTests;

// Chỉ lỗi kết nối hoặc lỗi PostgreSQL tạm thời mới trả 503; lỗi ràng buộc dữ liệu trả 409/400. Không cần database.
public sealed class ErrorHandlingTests
{
    private static DbUpdateException Wrap(string sqlState)
        => new("Save failed.", new PostgresException("violation", "ERROR", "ERROR", sqlState));

    [Fact]
    public void Connection_and_transient_postgres_errors_are_unavailable()
    {
        Assert.True(ErrorHandling.IsDatabaseUnavailable(new NpgsqlException("Connection refused.", new SocketException())));
        Assert.True(ErrorHandling.IsDatabaseUnavailable(Wrap(PostgresErrorCodes.TooManyConnections)));
        Assert.True(ErrorHandling.IsDatabaseUnavailable(Wrap(PostgresErrorCodes.SerializationFailure)));
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation, StatusCodes.Status409Conflict, ProblemCodes.Duplicate)]
    [InlineData(PostgresErrorCodes.ForeignKeyViolation, StatusCodes.Status409Conflict, ProblemCodes.Conflict)]
    [InlineData(PostgresErrorCodes.NotNullViolation, StatusCodes.Status400BadRequest, ProblemCodes.ValidationFailed)]
    [InlineData(PostgresErrorCodes.CheckViolation, StatusCodes.Status400BadRequest, ProblemCodes.ValidationFailed)]
    [InlineData(PostgresErrorCodes.StringDataRightTruncation, StatusCodes.Status400BadRequest, ProblemCodes.ValidationFailed)]
    [InlineData(PostgresErrorCodes.CharacterNotInRepertoire, StatusCodes.Status400BadRequest, ProblemCodes.ValidationFailed)]
    public void Constraint_violations_are_client_errors_not_503(string sqlState, int status, string code)
    {
        var exception = Wrap(sqlState);

        Assert.False(ErrorHandling.IsDatabaseUnavailable(exception));
        var violation = ErrorHandling.ClassifyConstraintViolation(exception);
        Assert.NotNull(violation);
        Assert.Equal(status, violation.Value.Status);
        Assert.Equal(code, violation.Value.Code);
    }

    [Fact]
    public void Other_errors_are_neither_unavailable_nor_constraint_violations()
    {
        var exception = new InvalidOperationException("Bug.");

        Assert.False(ErrorHandling.IsDatabaseUnavailable(exception));
        Assert.Null(ErrorHandling.ClassifyConstraintViolation(exception));
    }
}
