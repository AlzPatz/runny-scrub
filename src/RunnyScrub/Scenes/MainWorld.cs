namespace RunnyScrub.Scenes;

/// <summary>
/// The <c>main</c> object's tweakable constants (<c>mainscreen.js:9-150</c>) and the two game variables the main
/// screen's update sets (<c>:73-74</c>). The JS holds every value as a number, so they are doubles here (the slot
/// count is an int). Names are the JS names in PascalCase. The menu and game constants (<c>:79-150</c>) are data for
/// T10–T13.
/// </summary>
public sealed class MainWorld
{
    // RENDERING (mainscreen.js:9-19)
    public const double DepthSky = 0.9;
    public const double DepthBackgroundFar = 0.8;
    public const double DepthSpotlightsFar = 0.82;
    public const double DepthBackgroundNear = 0.7;
    public const double DepthSpotlightsNear = 0.72;
    public const double DepthCharacter = 0.65;
    public const double DepthPlatform = 0.6;
    public const double DepthFloor = 0.55;
    public const double DepthRain = 0.4;
    public const double DepthLightningCloseMin = 0.68;
    public const double DepthLightningCloseMax = 0.69;

    // PHYSICS (:22)
    public const double Gravity = 1400.0;

    // CHARACTER (:24-32)
    public const double CharacterWidth = 64.0;
    public const double CharacterHeight = 128.0;
    /// <summary>
    /// <c>character_longJumpGravFactor</c> (<c>:26</c>). The source of <see cref="Tuning.Original"/>'s
    /// <see cref="Tuning.LongJumpGravFactor"/>; nothing else reads it (the builder reads <see cref="Tuning"/>).
    /// </summary>
    public const double CharacterLongJumpGravFactor = 0.3;
    public const double CharacterJumpSpeed = 400.0;
    public const double CharacterSpeedBase = 475.0;
    public const double CharacterCollisionSidewaysBounce = 0.2;
    public const double CharacterCollisionBaseExt = 1.0;
    /// <summary>
    /// <c>character_longjumpgravfactor</c> (<c>:31</c>, lower case in the JS; a second copy of <c>:26</c>). Kept as the
    /// record of the JS's second copy; equal to <see cref="CharacterLongJumpGravFactor"/>, which is what
    /// <see cref="Tuning.Original"/> is written from. Nothing else reads it (the runner reads <see cref="Tuning"/>).
    /// </summary>
    public const double CharacterLongjumpgravfactor = 0.3;
    public const double CharacterAcc = 1200.0;

    // WORLD (:34-35)
    public const double WorldMenuScrollSpeed = 2000.0;
    /// <summary>How much of the delta is covered per frame (<c>:35</c>).</summary>
    public const double WorldMenuTargetYAttractionScalar = 0.1;

    // PLATFORMS & LEVEL (:37-55)
    public const double FloorY = -5000.0;
    public const double CeilingY = 5000.0;
    public const int PlatformMaxNumber = 25;
    public const double PlatformCreateDestroyDistance = 3000.0;
    public const double PlatformTrendChangeScalar = 0.03;
    public const double PlatformTextureSize = 256.0;
    public const double PlatformLowestHeight = 800.0;
    public const double PlatformDecreasingJumpHeightMin = 50.0;
    public const double PlatformDecreasingJumpHeightMax = 150.0;
    public const double PlatformSkipIslandGapPercentage = 0.25;
    public const double ProbabilityScalarForSkipJumpGap = 0.1;
    public const double ProbabilityScalarForShortJumpGap = 0.2;
    public const double DifficultyShortJumpMaxPercentage = 0.4;
    public const double DifficultyMaxJumpHeightPercentage = 0.9;
    public const double DifficultyBaseJumpHeightPercentage = 0.25;
    public const double DifficultyAdditionalJumpHeightPercentage = 0.25;
    public const double DifficultyPlatformMinSize = 80.0;
    public const double DifficultyPlatformMaxSize = 700.0;
    public const double DifficultyEndJumpBuffer = 10.0;

    // CONSTANTS (DO NOT CHANGE!) (:57-58)
    public const double DifficultyExponentialMin = -2.30259;
    public const double DifficultyExponentialMax = 0.0;

    // Menu properties (:79-140), data for T10-T13.
    public const double BgWhitebarThickness = 5.0;
    public const double BgGrayborderTimebeforeentrance = 2.0;
    public const double BgGrayborderTimetoenter = 0.5;
    public const double BgGrayborderPercentscreentocover = 0.5;
    public const double BgGrayborderDepth = 0.9;
    public const double BgGrayborderOpacity = 0.7;
    public const double BgWhitebarOpacity = 0.75;
    public const double BgWhitebarDepth = 0.89;
    public const double BgFrameBorderoffset = 20.0;
    public const double BgFrameStage1time = 0.2;
    public const double BgFrameStage2time = 0.7;
    public const double BgFrameBackgroundOpacity = 0.8;
    public const double BgFrameBackgroundDepth = 0.88;
    public const double BgFrameBorderDepth = 0.5;
    public const double BgFrameBorderOpacity = 0.95;
    public const double BgCornersquareEdgesizemultiplewhitebar = 2.0;
    public const double BgCornersquareNumberRotationsOnEntrance = 2;
    public const double BgMainIntroTime = 0.5;
    public const double BgLogodepth = 0.8;
    public const double BgLogoOpacity = 0.9;
    public const double BgButtondepth = 0.79;
    public const double TextboxBgDepth = 0.7;
    public const double TextboxTxtDepth = 0.6;
    public const double ToggleboxPicDepth = 0.65;
    public const double ToggleboxTexDepth = 0.64;
    public const double ButtonWarpSize = 400.0;
    public const double ButtonWarpTime = 0.5;
    public const double KeyWarpSize = 200.0;
    public const double KeyWarpTime = 0.3;
    public const double NuS1Time = 0.75;
    public const double NuS2Time = 0.75;
    public const double NuS3Time = 0.75;
    public const double TransTUnpass = 0.8;
    public const double TransTWebconnect = 0.5;
    public const double TransTWebdisplayresults = 0.5;
    public const double TransTWebdisplayresults2 = 1.2;
    public const double TitleTextDepth = 0.8;
    public const double KeyboardDepth = 0.7;
    public const double WebMsgDepth = 0.6;
    public const double WebMsgTextdepth = 0.55;
    public const double WebMsgPersistTime = 1.0;
    public const double WebMsgBacktotextentryTime = 1.4;
    public const double WebMsgBacktomainmenuTime = 1.2;
    public const double EndGameMinWaitScoreSubmit = 2.0;
    public const double DeadMsgFlashAmp = 0.1;
    public const double DeadMsgResultsSubmittedDisplayTime = 1.0;
    public const double DeadMsgServerMsgOut = 1.0;
    public const double EndGameHstableButtonIntroTime = 1.0;
    public const double EndGameHstableOscillationTime = 1.0;
    public const double EndGameSetupForRestartTime = 1.5;
    public const double EndGameSetupForMainmenuintroTime = 0.75;

    // Game properties (:145-150)
    public const double GIntroTime = 5.0;
    public const double GIntrofracStage1 = 0.5;
    public const double GIntrofracStage2 = 0.2;
    public const double GIntroMaxSpeedScalar = 2.0;
    public const double GIntroSpeedEnd = 0.0;
    public const double GIntroAvDisBetweenPlats = 512.0;

    /// <summary>
    /// <c>difficulty_currentScalar</c> (<c>:73</c>, 0 to 1). Undefined in the JS until the first update sets 0.3
    /// (<c>:166</c>); NaN stands in for undefined.
    /// </summary>
    public double DifficultyCurrentScalar { get; set; } = double.NaN;

    /// <summary>
    /// <c>character_SpeedTarget</c> (<c>:74</c>). Undefined until <c>initialise</c> sets <see cref="CharacterSpeedBase"/>
    /// (<c>:156</c>); NaN stands in for undefined.
    /// </summary>
    public double CharacterSpeedTarget { get; set; } = double.NaN;

    /// <summary>
    /// <c>justmissedplatform</c> (<c>:75</c>, "TO DO:: what is this for?"): set by the character on the wall hit
    /// (<c>character.js:301</c>); nothing reads it.
    /// </summary>
    public bool JustMissedPlatform { get; set; }

    /// <summary>
    /// The tuning profile; the long-jump gravity of the runner and the builder is read from it. Every construction
    /// that doesn't set it (tests, replays without a recorded gameplay tuning) gets <see cref="Engine.Tuning.Original"/>.
    /// </summary>
    public Engine.Tuning Tuning { get; init; } = Engine.Tuning.Original;
}
