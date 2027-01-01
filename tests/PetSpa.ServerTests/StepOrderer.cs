using System.Reflection;
using Xunit.Sdk;
using Xunit.v3;

namespace PetSpa.ServerTests;

// Thứ tự chạy của một bước kịch bản; các bước sau dùng dữ liệu do bước trước tạo.
[AttributeUsage(AttributeTargets.Method)]
internal sealed class StepAttribute(int order) : Attribute
{
    internal int Order { get; } = order;
}

// Sắp các test method theo [Step]; method thiếu [Step] bị từ chối để không chạy sai thứ tự.
public sealed class StepOrderer : ITestMethodOrderer
{
    public IReadOnlyCollection<TTestMethod?> OrderTestMethods<TTestMethod>(IReadOnlyCollection<TTestMethod?> testMethods)
        where TTestMethod : notnull, ITestMethod
        => testMethods.OrderBy(testMethod => Order(testMethod)).ToArray();

    private static int Order(ITestMethod? testMethod)
        => (testMethod as IXunitTestMethod)?.Method.GetCustomAttribute<StepAttribute>()?.Order
            ?? throw new InvalidOperationException($"{testMethod?.MethodName} needs a [Step] order.");
}

// Kịch bản chính chạy trước vì cần database trống; các lớp khác tự tạo dữ liệu nên chạy sau.
// Không có lớp này thì xUnit xáo thứ tự lớp, và dữ liệu của test khác làm hỏng kịch bản.
public sealed class ScenarioFirstOrderer : ITestClassOrderer
{
    public IReadOnlyCollection<TTestClass?> OrderTestClasses<TTestClass>(IReadOnlyCollection<TTestClass?> testClasses)
        where TTestClass : notnull, ITestClass
        => testClasses.OrderBy(testClass => testClass?.TestClassName == typeof(ServerScenarioTests).FullName ? 0 : 1).ToArray();
}
