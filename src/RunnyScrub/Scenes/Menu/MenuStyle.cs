namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The <c>mainScreen</c> menu properties the menu components and the frame read (<c>mainscreen.js:79-111,125</c>).
/// Doubles, as JS numbers; the screen size is <see cref="Engine.CoordinateHelper.Width"/>/<see cref="Engine.CoordinateHelper.Height"/>.
/// </summary>
public static class MenuStyle
{
    /// <summary><c>bg_whitebar_thickness</c>, <c>mainscreen.js:79</c>.</summary>
    public const double WhitebarThickness = 5.0;

    /// <summary><c>bg_grayborder_percentscreentocover</c>, <c>mainscreen.js:83</c>.</summary>
    public const double GrayborderPercentScreenToCover = 0.5;

    /// <summary><c>bg_grayborder_depth</c>, <c>mainscreen.js:84</c>.</summary>
    public const double GrayborderDepth = 0.9;

    /// <summary><c>bg_grayborder_opacity</c>, <c>mainscreen.js:85</c>.</summary>
    public const double GrayborderOpacity = 0.7;

    /// <summary><c>bg_whitebar_opacity</c>, <c>mainscreen.js:86</c>.</summary>
    public const double WhitebarOpacity = 0.75;

    /// <summary><c>bg_whitebar_depth</c>, <c>mainscreen.js:87</c>.</summary>
    public const double WhitebarDepth = 0.89;

    /// <summary><c>bg_frame_borderoffset</c>, <c>mainscreen.js:89</c>.</summary>
    public const double FrameBorderOffset = 20.0;

    /// <summary><c>bg_frame_background_opacity</c>, <c>mainscreen.js:92</c>.</summary>
    public const double FrameBackgroundOpacity = 0.8;

    /// <summary><c>bg_frame_background_depth</c>, <c>mainscreen.js:93</c>.</summary>
    public const double FrameBackgroundDepth = 0.88;

    /// <summary><c>bg_frame_border_depth</c>, <c>mainscreen.js:94</c>.</summary>
    public const double FrameBorderDepth = 0.5;

    /// <summary><c>bg_frame_border_opacity</c>, <c>mainscreen.js:95</c>.</summary>
    public const double FrameBorderOpacity = 0.95;

    /// <summary><c>bg_cornersquare_edgesizemultiplewhitebar</c>, <c>mainscreen.js:96</c>.</summary>
    public const double CornerSquareEdgeSizeMultipleWhitebar = 2.0;

    /// <summary><c>bg_logodepth</c>, <c>mainscreen.js:100</c>.</summary>
    public const double LogoDepth = 0.8;

    /// <summary><c>bg_logoOpacity</c>, <c>mainscreen.js:101</c>.</summary>
    public const double LogoOpacity = 0.9;

    /// <summary><c>bg_buttondepth</c>, <c>mainscreen.js:103</c>.</summary>
    public const double ButtonDepth = 0.79;

    /// <summary><c>textbox_bg_depth</c>, <c>mainscreen.js:104</c>.</summary>
    public const double TextboxBgDepth = 0.7;

    /// <summary><c>textbox_txt_depth</c>, <c>mainscreen.js:105</c>.</summary>
    public const double TextboxTxtDepth = 0.6;

    /// <summary><c>togglebox_pic_depth</c>, <c>mainscreen.js:106</c>.</summary>
    public const double ToggleboxPicDepth = 0.65;

    /// <summary><c>button_warp_size</c>, <c>mainscreen.js:108</c> (the director fires button shockwaves).</summary>
    public const double ButtonWarpSize = 400.0;

    /// <summary><c>button_warp_time</c>, <c>mainscreen.js:109</c>.</summary>
    public const double ButtonWarpTime = 0.5;

    /// <summary><c>key_warp_size</c>, <c>mainscreen.js:110</c> (<c>menu_keyboard.js:40</c>).</summary>
    public const double KeyWarpSize = 200.0;

    /// <summary><c>key_warp_time</c>, <c>mainscreen.js:111</c> (<c>menu_keyboard.js:40</c>).</summary>
    public const double KeyWarpTime = 0.3;

    /// <summary><c>keyboard_depth</c>, <c>mainscreen.js:125</c>.</summary>
    public const double KeyboardDepth = 0.7;
}
