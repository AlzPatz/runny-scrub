using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>scenarybuilder.js</c>, line for line: the parallax sky, far and near buildings and the floor, all tiles of
/// <c>spritesheet_1</c> (1024², <c>:239, :273</c>). <see cref="Update"/> places each layer from the camera focus and
/// the director's world bounds; <see cref="Draw"/> tiles them over the bounds. All values are doubles, as in the JS.
/// </summary>
public sealed class ScenaryBuilder(Director director)
{
    private const string Sheet = "spritesheet_1";

    // Helpers for the lightning / weather effects later (:8-10)
    public bool SkyMidOnScreen { get; private set; }
    public double SkyMidTopY { get; private set; } = double.NaN;
    public double SkyMidBottomY { get; private set; } = double.NaN;

    /// <summary>Keeps sampling off the neighbouring tile (<c>:12</c>).</summary>
    public const double TexCoordEdge = 0.001;

    // Fixed to the sprite tilesheet (:15-16)
    public const double Delta128 = 128.0 / 1024.0;
    public const double Delta256 = 256.0 / 1024.0;

    // Sky (:19-44)
    public const double SkyNumDark = 1;
    public const double SkyNumLight = 6;
    public const double SkyHorizontalScalar = 0.1;
    public const double SkyVertical256EquivTiles = SkyNumDark + ((SkyNumLight + 1) / 2);
    public const double SkyTotalHeight = SkyVertical256EquivTiles * 256.0;
    public const double SkyVerticalRatio = SkyTotalHeight / (MainWorld.CeilingY - MainWorld.FloorY);

    public const double SkyDarkX0 = 0.0 + TexCoordEdge;
    public const double SkyDarkX1 = Delta256 - TexCoordEdge;
    public const double SkyDarkY0 = (1.0 - Delta256) + TexCoordEdge;
    public const double SkyDarkY1 = 1.0 - TexCoordEdge;

    public const double SkyGradX0 = (1.0 * Delta128) + TexCoordEdge;
    public const double SkyGradX1 = (2.0 * Delta128) - TexCoordEdge;
    public const double SkyGradY0 = (4.0 * Delta128) + TexCoordEdge;
    public const double SkyGradY1 = (5.0 * Delta128) - TexCoordEdge;

    public const double SkyLightX0 = (1.0 * Delta128) + TexCoordEdge;
    public const double SkyLightX1 = (2.0 * Delta128) - TexCoordEdge;
    public const double SkyLightY0 = (5.0 * Delta128) + TexCoordEdge;
    public const double SkyLightY1 = (6.0 * Delta128) - TexCoordEdge;

    public const double FloorX0 = (0.0 * Delta128) + TexCoordEdge;
    public const double FloorX1 = (1.0 * Delta128) - TexCoordEdge;
    public const double FloorY0 = (4.0 * Delta128) + TexCoordEdge;
    public const double FloorY1 = (6.0 * Delta128) - TexCoordEdge;

    // Far background (:49-69)
    public const double BgFarNumBlank = 3;
    public const double BgFarNumMiddle = 3;
    public const double BgFarHorizontalScalar = 0.15;
    public const double BgFarVertical256EquivTiles = 1 + BgFarNumBlank + BgFarNumMiddle;
    public const double BgFarTotalHeight = BgFarVertical256EquivTiles * 256.0;
    public const double BgFarVerticalRatio = BgFarTotalHeight / (MainWorld.CeilingY - MainWorld.FloorY);

    public const double BgFarBuildingTops1X0 = (1.0 * Delta256) + TexCoordEdge;
    public const double BgFarBuildingTops1X1 = (2.0 * Delta256) - TexCoordEdge;
    public const double BgFarBuildingTops1Y0 = (3.0 * Delta256) + TexCoordEdge;
    public const double BgFarBuildingTops1Y1 = (4.0 * Delta256) - TexCoordEdge;

    public const double BgFarBuildingTops2X0 = (2.0 * Delta256) + TexCoordEdge;
    public const double BgFarBuildingTops2X1 = (3.0 * Delta256) - TexCoordEdge;
    public const double BgFarBuildingTops2Y0 = (3.0 * Delta256) + TexCoordEdge;
    public const double BgFarBuildingTops2Y1 = (4.0 * Delta256) - TexCoordEdge;

    public const double BgFarBuildingMiddleX0 = (3.0 * Delta256) + TexCoordEdge;
    public const double BgFarBuildingMiddleX1 = (4.0 * Delta256) - TexCoordEdge;
    public const double BgFarBuildingMiddleY0 = (3.0 * Delta256) + TexCoordEdge;
    public const double BgFarBuildingMiddleY1 = (4.0 * Delta256) - TexCoordEdge;

    // Near background (:72-92)
    public const double BgNearNumBlank = 4;
    public const double BgNearNumMiddle = 7;
    public const double BgNearHorizontalScalar = 0.2;
    public const double BgNearVertical256EquivTiles = 1 + BgNearNumBlank + BgNearNumMiddle;
    public const double BgNearTotalHeight = BgNearVertical256EquivTiles * 256.0;
    /// <summary>Computed but never read: <c>updateBGNear</c> uses the far ratio (<c>:190</c>, kept).</summary>
    public const double BgNearVerticalRatio = BgNearTotalHeight / (MainWorld.CeilingY - MainWorld.FloorY);

    public const double BgNearBuildingTops1X0 = (1.0 * Delta256) + TexCoordEdge;
    public const double BgNearBuildingTops1X1 = (2.0 * Delta256) - TexCoordEdge;
    public const double BgNearBuildingTops1Y0 = (2.0 * Delta256) + TexCoordEdge;
    public const double BgNearBuildingTops1Y1 = (3.0 * Delta256) - TexCoordEdge;

    public const double BgNearBuildingTops2X0 = (2.0 * Delta256) + TexCoordEdge;
    public const double BgNearBuildingTops2X1 = (3.0 * Delta256) - TexCoordEdge;
    public const double BgNearBuildingTops2Y0 = (2.0 * Delta256) + TexCoordEdge;
    public const double BgNearBuildingTops2Y1 = (3.0 * Delta256) - TexCoordEdge;

    public const double BgNearBuildingMiddleX0 = (3.0 * Delta256) + TexCoordEdge;
    public const double BgNearBuildingMiddleX1 = (4.0 * Delta256) - TexCoordEdge;
    public const double BgNearBuildingMiddleY0 = (2.0 * Delta256) + TexCoordEdge;
    public const double BgNearBuildingMiddleY1 = (3.0 * Delta256) - TexCoordEdge;

    // :119-121
    public const double BgFarShift = 4;
    public const double BgNearShift = 37;
    public const int LengthOfPsuedoSequence = 100;

    // The first 100 digits of π (:122-125), reduced to odd/even (:129-131). A Float32Array in the JS; the values
    // are 0 and 1 either way.
    private static readonly double[] PseudoRandomBinaryResult = BuildPseudoRandomBinaryResult();

    // Working variables (:95-117)
    public bool Bottomfound { get; private set; }
    public double CurrentX { get; private set; } = double.NaN;
    public double CurrentY { get; private set; } = double.NaN;
    public double RowBottom { get; private set; } = double.NaN;
    public double RowMiddle { get; private set; } = double.NaN;
    public double ColumnMiddle { get; private set; } = double.NaN;
    public bool IsFloorVisible { get; private set; }
    public double SkyStartX { get; private set; } = double.NaN;
    public double SkyStartY { get; private set; } = double.NaN;
    public double SkyExtraTop { get; private set; } = double.NaN;
    public double AbsoluteVerticalDistanceToCeiling { get; private set; } = double.NaN;
    public double SkyVerticalDistanceToTop { get; private set; } = double.NaN;
    public double DivisorFloat { get; private set; } = double.NaN;
    public double DivisorInt { get; private set; } = double.NaN;
    public double BgFarVerticalDistanceToCeiling { get; private set; } = double.NaN;
    public double BgFarStartX { get; private set; } = double.NaN;
    public double BgFarStartY { get; private set; } = double.NaN;
    public double BgFarStartInt { get; private set; } = double.NaN;
    public double BgNearVerticalDistanceToCeiling { get; private set; } = double.NaN;
    public double BgNearStartX { get; private set; } = double.NaN;
    public double BgNearStartY { get; private set; } = double.NaN;
    public double BgNearStartInt { get; private set; } = double.NaN;
    public double FloorStartX { get; private set; } = double.NaN;
    public double FloorStartY { get; private set; } = double.NaN;
    public double OriginFinder { get; private set; } = double.NaN;

    // :133-134
    public double TransferWorldYOfTopBgfarRow { get; private set; } = double.NaN;
    public double TransferWorldYOfTopBgnearRow { get; private set; } = double.NaN;

    private static double[] BuildPseudoRandomBinaryResult()
    {
        double[] digits =
        [
            3, 1, 4, 1, 5, 9, 2, 6, 5, 3, 5, 8, 9, 7, 9, 3, 2, 3, 8, 4, 6, 2, 6, 4, 3,
            3, 8, 3, 2, 7, 9, 5, 0, 2, 8, 8, 4, 1, 9, 7, 1, 6, 9, 3, 9, 9, 3, 7, 5, 1,
            0, 5, 8, 2, 0, 9, 7, 4, 9, 4, 4, 5, 9, 2, 3, 0, 7, 8, 1, 6, 4, 0, 6, 2, 8,
            6, 2, 0, 8, 9, 9, 8, 6, 2, 8, 0, 3, 4, 8, 2, 5, 3, 4, 2, 1, 1, 7, 0, 6, 7,
        ];
        for (var i = 0; i < LengthOfPsuedoSequence; i++)
        {
            digits[i] = digits[i] % 2;
        }

        return digits;
    }

    /// <summary><c>returnBGTopPartFromTileCount</c> (<c>scenarybuilder.js:137-144</c>): the π bit for a tile count.</summary>
    public static double ReturnBGTopPartFromTileCount(double x)
    {
        x = Math.Floor(x);
        if (x < 0)
        {
            x = 0;
        }

        while (x >= LengthOfPsuedoSequence)
        {
            x -= LengthOfPsuedoSequence;
        }

        return PseudoRandomBinaryResult[(int)x];
    }

    /// <summary><c>update</c> (<c>scenarybuilder.js:146-152</c>).</summary>
    public void Update()
    {
        AbsoluteVerticalDistanceToCeiling = MainWorld.CeilingY - director.CameraFocusY;
        UpdateSky();
        UpdateBGFar();
        UpdateBGNear();
        UpdateFloor();
    }

    /// <summary><c>updateSky</c> (<c>scenarybuilder.js:154-172</c>).</summary>
    private void UpdateSky()
    {
        // :156-159 the world y of the top of the sky (moves with the ratio against the absolute world)
        SkyVerticalDistanceToTop = AbsoluteVerticalDistanceToCeiling * SkyVerticalRatio;
        SkyStartY = director.CameraFocusY + SkyVerticalDistanceToTop;
        SkyStartY = Math.Floor(SkyStartY);
        // :161-165 the sky must reach the top of the screen: extra top rows if needed
        SkyExtraTop = 0;
        while (SkyStartY < director.CameraWorldTop)
        {
            SkyStartY += 256.0;
            SkyExtraTop++;
        }

        // :167-171 horizontal start
        SkyStartX = director.CameraWorldLeft * SkyHorizontalScalar;
        DivisorFloat = SkyStartX / 256.0;
        DivisorInt = Math.Floor(DivisorFloat);
        SkyStartX = director.CameraWorldLeft - ((DivisorFloat - DivisorInt) * 256.0);
        SkyStartX = Math.Floor(SkyStartX);
    }

    /// <summary><c>updateBGFar</c> (<c>scenarybuilder.js:174-186</c>).</summary>
    private void UpdateBGFar()
    {
        BgFarVerticalDistanceToCeiling = AbsoluteVerticalDistanceToCeiling * BgFarVerticalRatio;
        BgFarStartY = director.CameraFocusY + BgFarVerticalDistanceToCeiling;
        BgFarStartY = Math.Floor(BgFarStartY);
        BgFarStartX = director.CameraWorldLeft * BgFarHorizontalScalar;
        DivisorFloat = BgFarStartX / 256.0;
        DivisorInt = Math.Floor(DivisorFloat);
        BgFarStartInt = DivisorInt;
        BgFarStartX = director.CameraWorldLeft - ((DivisorFloat - DivisorInt) * 256.0);
        BgFarStartX = Math.Floor(BgFarStartX);
    }

    /// <summary><c>updateBGNear</c> (<c>scenarybuilder.js:188-200</c>); it uses the far layer's ratio (<c>:190</c>, kept).</summary>
    private void UpdateBGNear()
    {
        BgNearVerticalDistanceToCeiling = AbsoluteVerticalDistanceToCeiling * BgFarVerticalRatio;
        BgNearStartY = director.CameraFocusY + BgNearVerticalDistanceToCeiling;
        BgNearStartY = Math.Floor(BgNearStartY);
        BgNearStartX = director.CameraWorldLeft * BgNearHorizontalScalar;
        DivisorFloat = BgNearStartX / 256.0;
        DivisorInt = Math.Floor(DivisorFloat);
        BgNearStartInt = DivisorInt;
        BgNearStartX = director.CameraWorldLeft - ((DivisorFloat - DivisorInt) * 256.0);
        BgNearStartX = Math.Floor(BgNearStartX);
    }

    /// <summary><c>updateFloor</c> (<c>scenarybuilder.js:202-215</c>).</summary>
    private void UpdateFloor()
    {
        IsFloorVisible = false;
        if (director.CameraWorldBottom < MainWorld.FloorY + 256.0)
        {
            IsFloorVisible = true;
            FloorStartY = MainWorld.FloorY + 256.0;
            OriginFinder = director.CameraWorldLeft;
            DivisorFloat = OriginFinder / 128.0;
            DivisorInt = Math.Floor(DivisorFloat);
            FloorStartX = director.CameraWorldLeft - ((DivisorFloat - DivisorInt) * 128.0);
            FloorStartX = Math.Floor(FloorStartX);
        }
    }

    /// <summary><c>draw</c> (<c>scenarybuilder.js:217-222</c>): sky, far buildings, near buildings, floor.</summary>
    public void Draw(StepDrawList list)
    {
        DrawSky(list);
        DrawBGFar(list);
        DrawBGNear(list);
        DrawFloor(list);
    }

    // graphics.requestDraw(true, false, "spritesheet_1", x, y, w, h, 0, depth, 1, 1, 1, 1, u0, v0, u1, v1)
    private static void Tile(
        StepDrawList list, double x, double y, double w, double h, double depth,
        double u0, double v0, double u1, double v1) =>
        list.Draw(
            Sheet, (float)x, (float)y, (float)w, (float)h, 0f, (float)depth, 1f, 1f, 1f, 1f,
            (float)u0, (float)v0, (float)u1, (float)v1);

    /// <summary><c>drawSky</c> (<c>scenarybuilder.js:224-388</c>).</summary>
    private void DrawSky(StepDrawList list)
    {
        SkyMidOnScreen = false; // true once the sky gradient is drawn
        Bottomfound = false;
        CurrentY = SkyStartY;
        // :229-260 extra rows at the top so no part of the screen lacks sky
        if (SkyExtraTop > 0)
        {
            for (double row = 0; row < SkyExtraTop; row++)
            {
                RowBottom = CurrentY - 256.0;
                if (RowBottom < director.CameraWorldTop)
                {
                    CurrentX = SkyStartX;
                    RowMiddle = 0.5 * (CurrentY + RowBottom);
                    while (CurrentX <= director.CameraWorldRight)
                    {
                        ColumnMiddle = CurrentX + 128.0;
                        Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthSky, SkyDarkX0, SkyDarkY0, SkyDarkX1, SkyDarkY1);
                        CurrentX += 256.0;
                    }

                    if (RowBottom < director.CameraWorldBottom)
                    {
                        Bottomfound = true;
                        // :255 row = sky_extra_top ends the loop after this pass
                        row = SkyExtraTop;
                    }
                }

                CurrentY -= 256.0;
            }
        }

        if (Bottomfound)
        {
            return;
        }

        // :265-291 the dark rows at the top
        for (var row = 0; row < SkyNumDark && !Bottomfound; row++)
        {
            RowBottom = CurrentY - 256.0;
            RowMiddle = 0.5 * (CurrentY + RowBottom);
            CurrentX = SkyStartX;
            while (CurrentX <= director.CameraWorldRight)
            {
                ColumnMiddle = CurrentX + 128.0;
                Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthSky, SkyDarkX0, SkyDarkY0, SkyDarkX1, SkyDarkY1);
                CurrentX += 256.0;
            }

            if (RowBottom < director.CameraWorldBottom)
            {
                Bottomfound = true;
            }

            CurrentY -= 256.0;
        }

        if (Bottomfound)
        {
            return;
        }

        // :295-325 the sky gradient
        RowBottom = CurrentY - 128.0;
        // :297-300 lightning helper
        SkyMidOnScreen = true;
        SkyMidTopY = CurrentY;
        SkyMidBottomY = RowBottom;

        if (RowBottom < director.CameraWorldBottom)
        {
            Bottomfound = true;
        }

        RowMiddle = 0.5 * (CurrentY + RowBottom);
        CurrentX = SkyStartX;
        while (CurrentX <= director.CameraWorldRight)
        {
            ColumnMiddle = CurrentX + 64.0;
            Tile(list, ColumnMiddle, RowMiddle, 128.0, 128.0, MainWorld.DepthSky, SkyGradX0, SkyGradY0, SkyGradX1, SkyGradY1);
            CurrentX += 128.0;
        }

        CurrentY -= 128.0;
        if (Bottomfound)
        {
            return;
        }

        // :329-356 the light bottom part of the sky
        for (var row = 0; row < SkyNumLight && !Bottomfound; row++)
        {
            RowBottom = CurrentY - 128.0;
            RowMiddle = 0.5 * (RowBottom + CurrentY);
            CurrentX = SkyStartX;
            while (CurrentX <= director.CameraWorldRight)
            {
                ColumnMiddle = CurrentX + 64.0;
                Tile(list, ColumnMiddle, RowMiddle, 128.0, 128.0, MainWorld.DepthSky, SkyLightX0, SkyLightY0, SkyLightX1, SkyLightY1);
                CurrentX += 128.0;
            }

            if (RowBottom < director.CameraWorldBottom)
            {
                Bottomfound = true;
            }

            CurrentY -= 128.0;
        }

        if (Bottomfound)
        {
            return;
        }

        // :360-387 make sure the sky reaches the bottom of the screen
        while (!Bottomfound)
        {
            // :362 row_bottom = current_y -= 128 (both take the decremented value; kept)
            CurrentY -= 128.0;
            RowBottom = CurrentY;
            RowMiddle = 0.5 * (CurrentY + RowBottom);
            CurrentX = SkyStartX;
            while (CurrentX <= director.CameraWorldRight)
            {
                ColumnMiddle = CurrentX + 64.0;
                Tile(list, ColumnMiddle, RowMiddle, 128.0, 128.0, MainWorld.DepthSky, SkyLightX0, SkyLightY0, SkyLightX1, SkyLightY1);
                CurrentX += 128.0;
            }

            if (RowBottom < director.CameraWorldBottom)
            {
                Bottomfound = true;
            }

            CurrentY -= 128.0;
        }
    }

    /// <summary><c>drawBGFar</c> (<c>scenarybuilder.js:390-482</c>).</summary>
    private void DrawBGFar(StepDrawList list)
    {
        Bottomfound = false;
        CurrentY = BgFarStartY;
        // :393-396 skip the blank rows at the top
        for (var row = 0; row < BgFarNumBlank; row++)
        {
            CurrentY -= 256.0;
        }

        RowBottom = CurrentY - 256.0;

        RowMiddle = 0.5 * (RowBottom + CurrentY);
        TransferWorldYOfTopBgfarRow = RowMiddle;
        // :401-443 the building tops, chosen by the π bit
        var farCount = 0;
        CurrentX = BgFarStartX;
        while (CurrentX <= director.CameraWorldRight)
        {
            var topToDraw = ReturnBGTopPartFromTileCount(BgFarStartInt + farCount + BgFarShift);
            ColumnMiddle = CurrentX + 128.0;
            switch (topToDraw)
            {
                case 0.0:
                    Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthBackgroundFar,
                        BgFarBuildingTops1X0, BgFarBuildingTops1Y0, BgFarBuildingTops1X1, BgFarBuildingTops1Y1);
                    break;
                case 1.0:
                    Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthBackgroundFar,
                        BgFarBuildingTops2X0, BgFarBuildingTops2Y0, BgFarBuildingTops2X1, BgFarBuildingTops2Y1);
                    break;
            }

            CurrentX += 256.0;
            farCount++;
        }

        if (RowBottom < director.CameraWorldBottom)
        {
            Bottomfound = true;
        }

        if (Bottomfound)
        {
            return;
        }

        CurrentY -= 256.0;
        // :451-481 the building middles down to the bottom of the screen
        while (!Bottomfound)
        {
            CurrentX = BgFarStartX;
            RowBottom = CurrentY - 256.0;
            RowMiddle = 0.5 * (CurrentY + RowBottom);
            while (CurrentX <= director.CameraWorldRight)
            {
                ColumnMiddle = CurrentX + 128.0;
                Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthBackgroundFar,
                    BgFarBuildingMiddleX0, BgFarBuildingMiddleY0, BgFarBuildingMiddleX1, BgFarBuildingMiddleY1);
                CurrentX += 256.0;
            }

            if (RowBottom < director.CameraWorldBottom)
            {
                Bottomfound = true;
            }

            if (Bottomfound)
            {
                return;
            }

            CurrentY -= 256.0;
        }
    }

    /// <summary><c>drawBGNear</c> (<c>scenarybuilder.js:484-575</c>).</summary>
    private void DrawBGNear(StepDrawList list)
    {
        Bottomfound = false;
        CurrentY = BgNearStartY;
        // :487-490 skip the blank rows at the top
        for (var row = 0; row < BgNearNumBlank; row++)
        {
            CurrentY -= 256.0;
        }

        RowBottom = CurrentY - 256.0;
        RowMiddle = 0.5 * (RowBottom + CurrentY);
        TransferWorldYOfTopBgnearRow = RowMiddle;
        // :494-536 the building tops, chosen by the π bit
        var nearCount = 0;
        CurrentX = BgNearStartX;
        while (CurrentX <= director.CameraWorldRight)
        {
            var topToDraw = ReturnBGTopPartFromTileCount(BgNearStartInt + nearCount + BgNearShift);
            ColumnMiddle = CurrentX + 128.0;
            switch (topToDraw)
            {
                case 0.0:
                    Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthBackgroundNear,
                        BgNearBuildingTops1X0, BgNearBuildingTops1Y0, BgNearBuildingTops1X1, BgNearBuildingTops1Y1);
                    break;
                case 1.0:
                    Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthBackgroundNear,
                        BgNearBuildingTops2X0, BgNearBuildingTops2Y0, BgNearBuildingTops2X1, BgNearBuildingTops2Y1);
                    break;
            }

            CurrentX += 256.0;
            nearCount++;
        }

        if (RowBottom < director.CameraWorldBottom)
        {
            Bottomfound = true;
        }

        if (Bottomfound)
        {
            return;
        }

        CurrentY -= 256.0;
        // :544-574 the building middles down to the bottom of the screen
        while (!Bottomfound)
        {
            CurrentX = BgNearStartX;
            RowBottom = CurrentY - 256.0;
            RowMiddle = 0.5 * (CurrentY + RowBottom);
            while (CurrentX <= director.CameraWorldRight)
            {
                ColumnMiddle = CurrentX + 128.0;
                Tile(list, ColumnMiddle, RowMiddle, 256.0, 256.0, MainWorld.DepthBackgroundNear,
                    BgNearBuildingMiddleX0, BgNearBuildingMiddleY0, BgNearBuildingMiddleX1, BgNearBuildingMiddleY1);
                CurrentX += 256.0;
            }

            if (RowBottom < director.CameraWorldBottom)
            {
                Bottomfound = true;
            }

            if (Bottomfound)
            {
                return;
            }

            CurrentY -= 256.0;
        }
    }

    /// <summary><c>drawFloor</c> (<c>scenarybuilder.js:578-606</c>): 128×256 tiles, only when visible.</summary>
    private void DrawFloor(StepDrawList list)
    {
        if (IsFloorVisible)
        {
            CurrentY = FloorStartY;
            while (CurrentY > director.CameraWorldBottom)
            {
                CurrentX = FloorStartX;
                RowMiddle = CurrentY - 128.0;
                while (CurrentX <= director.CameraWorldRight)
                {
                    ColumnMiddle = CurrentX + 64.0;
                    Tile(list, ColumnMiddle, RowMiddle, 128.0, 256.0, MainWorld.DepthFloor, FloorX0, FloorY0, FloorX1, FloorY1);
                    CurrentX += 128.0;
                }

                CurrentY -= 256.0;
            }
        }
    }
}
