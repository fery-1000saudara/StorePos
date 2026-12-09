using Microsoft.Extensions.Hosting;
using StorePos.Application.Common.Interfaces;

namespace StorePos.Infrastructure.Services;

public sealed class EnvironmentInfo(IHostEnvironment environment) : IEnvironmentInfo
{
    public bool IsDevelopment => environment.IsDevelopment();
}
