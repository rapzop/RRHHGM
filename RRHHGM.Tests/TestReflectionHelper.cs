using System.Reflection;

namespace RRHHGM.Tests;

internal static class TestReflectionHelper
{
    public static T InvokePrivateStatic<T>(Type targetType, string methodName, params object[] args)
    {
        var method = targetType.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        var result = method!.Invoke(null, args);
        Assert.NotNull(result);
        return (T)result!;
    }
}
