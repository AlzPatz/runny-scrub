using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>What a scene gets for one fixed step: the step's input, the step's draw list and the scene manager.</summary>
public sealed record StepContext(StepInputState Input, StepDrawList Draw, SceneManager Scenes);
