using StorePos.Application.Common.Interfaces;

namespace StorePos.Tests.Helpers;

public sealed class FakeEnvironmentInfo(bool isDevelopment = true) : IEnvironmentInfo
{
    public bool IsDevelopment { get; } = isDevelopment;
}
