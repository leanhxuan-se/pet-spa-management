using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Bắt buộc tuyến HTTP khai báo quyền bằng chính sách có tên trong AuthorizationPolicies.
// RequireAuthorization() rỗng, chính sách viết tại chỗ (lambda) hoặc RequireRole sẽ làm quyền ở tầng route lệch khỏi ma trận quyền.
internal static class EndpointAuthorization
{
    internal static void Check(string sourceDirectory, ISet<string> violations)
    {
        var files = Directory.EnumerateFiles(Path.Combine(sourceDirectory, "PetSpa.Modules"), "*.cs", SearchOption.AllDirectories)
            .Where(path => path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("Endpoints"))
            .Concat(Directory.EnumerateFiles(Path.Combine(sourceDirectory, "PetSpa.Api", "Composition"), "*.cs"))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

        foreach (var file in files)
        {
            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot();
            foreach (var call in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name })
                    continue;

                var arguments = call.ArgumentList.Arguments;
                var problem = name switch
                {
                    "RequireAuthorization" when arguments.Count == 0 =>
                        "RequireAuthorization() without a named policy",
                    "RequireAuthorization" when arguments.Any(argument => argument.Expression is LambdaExpressionSyntax) =>
                        "RequireAuthorization with an inline policy",
                    "RequireAuthorization" when arguments.Any(argument => !IsNamedPolicy(argument.Expression)) =>
                        "RequireAuthorization with a policy outside AuthorizationPolicies",
                    "RequireRole" => "RequireRole instead of a named policy",
                    _ => null
                };
                if (problem is null)
                    continue;

                var line = call.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                violations.Add($"{Path.GetRelativePath(sourceDirectory, file)}:{line}: {problem}.");
            }
        }
    }

    // Chấp nhận AuthorizationPolicies.Xxx, đúng nguồn tên chính sách được đăng ký.
    private static bool IsNamedPolicy(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "AuthorizationPolicies" } };
}
