using System.Collections;
using Yak2D;

namespace RunnyScrub.Tools;

/// <summary>
/// The graphics API override from the environment: RUNNY_GRAPHICS_API=Vulkan or OpenGL sets
/// <c>StartupConfig.PreferredGraphicsApi</c> (<see cref="RunnyApp.CreateStartupConfig(CaptureSettings, bool, GraphicsApi)"/>).
/// Only the exact values <c>Vulkan</c> and <c>OpenGL</c> (surrounding whitespace ignored) count; unset, empty or anything
/// else gives <see cref="GraphicsApi.SystemDefault"/>. It is only for checking the OpenGL path: it is not a check-mode
/// switch (<see cref="WindowSettings.CheckMode"/>) and does not change the tuning.
/// </summary>
public static class GraphicsApiSettings
{
    public const string Key = "RUNNY_GRAPHICS_API";

    public static GraphicsApi FromEnvironment() => Parse(Environment.GetEnvironmentVariables());

    public static GraphicsApi Parse(IDictionary env) =>
        (env[Key] as string)?.Trim() switch
        {
            "Vulkan" => GraphicsApi.Vulkan,
            "OpenGL" => GraphicsApi.OpenGL,
            _ => GraphicsApi.SystemDefault,
        };
}
