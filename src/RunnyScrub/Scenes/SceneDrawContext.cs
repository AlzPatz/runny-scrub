using Yak2D;
using RunnyScrub.Audio;

namespace RunnyScrub.Scenes;

/// <summary>What the app hands a scene each frame: the yak2d drawing/input services, the draw stage and the sound.</summary>
public sealed record SceneDrawContext(IDrawing Drawing, IInput Input, IDrawStage Stage, SoundManager Sound);
