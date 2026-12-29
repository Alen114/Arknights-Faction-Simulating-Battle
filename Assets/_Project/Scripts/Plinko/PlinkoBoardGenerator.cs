using System;
using UnityEngine;
using ArknightsPlinko.Core;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    public struct PlinkoBoardVisualTheme
    {
        public Sprite UpperBoardPanel;
        public Sprite LowerBoardPanel;
        public Sprite PegMetal;
        public Sprite CannonHub;
        public Sprite CannonBarrel;
        public Sprite HazardRamp;
        public Sprite OrbSoftGlow;
    }

    public sealed class PlinkoBoardBuildResult
    {
        public Vector2 UpperLauncherLocalPos;
        public Vector2 LowerLauncherLocalPos;
        public Transform UpperCannonPivot;
        public Transform LowerCannonPivot;
        public Transform UpperCannonBarrel;
        public Transform LowerCannonBarrel;
        public PlinkoConveyorPegTrack UpperPegTrack;
        public PlinkoConveyorPegTrack LowerPegTrack;
        public PlinkoSlidingLockWall LowerLockWall;
        public PlinkoSlotGate[] UnitGates = new PlinkoSlotGate[4];
        public Vector2[] UpperSlotLabelLocalPositions = new Vector2[3];
        public Vector2[] LowerSlotLabelLocalPositions = new Vector2[4];
        public Vector2 SupplyBadgeLocalPos;
    }

    public static class PlinkoBoardGenerator
    {
        // Slots and launchers are floor-relative. Each conveyor levels out at its chamber's center.
        public const float BoardWidth = 7.6f;
        public const float UpperCenterY = 1.30f;
        public const float UpperHeight = 2.38f;
        public const float LowerCenterY = -1.30f;
        public const float LowerHeight = 2.38f;
        public const float DefaultFullUnlockSeconds = 180f;

        // Restoring SPLIT to one fifth gives SKILL and UNIT an extra 7/240 each.
        public const float UpperSkillWidthFraction = 101f / 240f;
        public const float UpperSplitWidthFraction = 48f / 240f;
        public const float UpperUnitWidthFraction = 91f / 240f;

        public static float GetUpperSlotWidth(int index)
        {
            switch (index)
            {
                case 0: return BoardWidth * UpperSkillWidthFraction;
                case 1: return BoardWidth * UpperSplitWidthFraction;
                default: return BoardWidth * UpperUnitWidthFraction;
            }
        }

        public static float GetUpperSlotCenterLocalX(int index)
        {
            float halfW = BoardWidth * 0.5f;
            float skillW = BoardWidth * UpperSkillWidthFraction;
            float splitW = BoardWidth * UpperSplitWidthFraction;
            float unitW = BoardWidth * UpperUnitWidthFraction;
            switch (index)
            {
                case 0: return -halfW + skillW * 0.5f;
                case 1: return -halfW + skillW + splitW * 0.5f;
                default: return halfW - unitW * 0.5f;
            }
        }

        private static Sprite _sharedSquareSprite;
        private static Sprite _sharedCircleSprite;

        public static PlinkoBoardBuildResult Build(
            Transform parent,
            float mirrorX,
            int boardLayer,
            PlinkoBoardConfigSO config,
            FactionDefinitionSO faction,
            PhysicsMaterial2D bounceMat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit,
            PlinkoBoardVisualTheme theme = default(PlinkoBoardVisualTheme),
            Action<Vector3> onPegHit = null)
        {
            Sprite squareSprite = GetSharedSquareSprite();
            Sprite circleSprite = GetSharedCircleSprite();
            PlinkoBoardBuildResult result = new PlinkoBoardBuildResult();
            Color accentColor = faction != null ? faction.themeColor : new Color(0.9f, 0.7f, 0.2f, 1f);

            float upperFloorY = UpperCenterY - UpperHeight * 0.5f;
            float lowerFloorY = LowerCenterY - LowerHeight * 0.5f;

            // 1. Upper chamber (DELIVERY BOARD): top-cropped frosted plate, 45° hazard ramp, curved conveyor-belt rotating peg track
            BuildChamber(parent, "UpperChamber", UpperCenterY, UpperHeight, boardLayer, theme.UpperBoardPanel, squareSprite, bounceMat);
            BuildHazardRamp(parent, "UpperHazardRamp", UpperCenterY, UpperHeight, true, mirrorX, boardLayer, theme.HazardRamp, squareSprite, bounceMat);
            result.UpperPegTrack = BuildConveyorArcTrack(
                parent, "UpperConveyorTrack", "UpperPeg",
                config != null ? Mathf.Clamp(config.upperPegCols, 8, 12) : 10,
                -2.85f * mirrorX, 3.45f * mirrorX,
                UpperCenterY, 1.00f,
                0.105f, -86f * mirrorX,
                mirrorX, boardLayer, theme.PegMetal, squareSprite, bounceMat, onPegHit);
            BuildUpperSlots(parent, mirrorX, boardLayer, squareSprite, bounceMat, onSlotHit, result.UpperSlotLabelLocalPositions);
            result.UpperLauncherLocalPos = new Vector2(-3.42f * mirrorX, upperFloorY + 1.07f);
            result.UpperCannonPivot = BuildCannonVisual(parent, "UpperCannon", result.UpperLauncherLocalPos, boardLayer, theme.CannonHub, theme.CannonBarrel, squareSprite, circleSprite, accentColor, out result.UpperCannonBarrel);
            result.SupplyBadgeLocalPos = new Vector2(-2.90f * mirrorX, UpperCenterY + UpperHeight * 0.5f - 0.24f);

            // 2. Lower chamber (CARGO UNITS): top-cropped plate, 45° inner ramp, curved conveyor pegs, live Spine standees + vertical sliding lock wall
            BuildChamber(parent, "LowerChamber", LowerCenterY, LowerHeight, boardLayer, theme.LowerBoardPanel, squareSprite, bounceMat);
            BuildHazardRamp(parent, "LowerHazardRamp", LowerCenterY, LowerHeight, false, mirrorX, boardLayer, theme.HazardRamp, squareSprite, bounceMat);
            result.LowerPegTrack = BuildConveyorArcTrack(
                parent, "LowerConveyorTrack", "LowerPeg",
                config != null ? Mathf.Clamp(config.lowerPegCols, 7, 11) : 9,
                2.85f * mirrorX, -3.35f * mirrorX,
                LowerCenterY, 0.74f,
                0.115f, 94f * mirrorX,
                mirrorX, boardLayer, theme.PegMetal, squareSprite, bounceMat, onPegHit);
            BuildLowerUnitSlots(parent, mirrorX, boardLayer, faction, squareSprite, bounceMat, onSlotHit, result.UnitGates, result.LowerSlotLabelLocalPositions);
            result.LowerLockWall = BuildSlidingLockWall(parent, mirrorX, boardLayer, faction, squareSprite, bounceMat, accentColor);
            result.LowerLauncherLocalPos = new Vector2(3.42f * mirrorX, lowerFloorY + 1.13f);
            result.LowerCannonPivot = BuildCannonVisual(parent, "LowerCannon", result.LowerLauncherLocalPos, boardLayer, theme.CannonHub, theme.CannonBarrel, squareSprite, circleSprite, accentColor, out result.LowerCannonBarrel);

            return result;
        }

        private static void BuildChamber(
            Transform parent, string name, float centerY, float height,
            int layer, Sprite panelSprite, Sprite fallbackSquare, PhysicsMaterial2D mat)
        {
            float halfW = BoardWidth * 0.5f;
            float halfH = height * 0.5f;

            // Frosted light plate (uses 4x anti-aliased PNG when present, cleanly scaled to exact board size)
            GameObject bg = new GameObject(name + "_Backdrop");
            bg.transform.SetParent(parent, false);
            bg.transform.localPosition = new Vector3(0f, centerY, 0f);
            bg.layer = layer;
            SpriteRenderer bgSr = bg.AddComponent<SpriteRenderer>();
            if (panelSprite != null)
            {
                bgSr.sprite = panelSprite;
                bgSr.color = Color.white;
                Bounds b = panelSprite.bounds;
                bg.transform.localScale = new Vector3(
                    BoardWidth / Mathf.Max(0.01f, b.size.x),
                    height / Mathf.Max(0.01f, b.size.y),
                    1f);
            }
            else
            {
                bgSr.sprite = fallbackSquare;
                bgSr.color = new Color(0.90f, 0.92f, 0.94f, 1f);
                bg.transform.localScale = new Vector3(BoardWidth - 0.06f, height - 0.06f, 1f);
            }
            bgSr.sortingOrder = 0;

            // Outer industrial physics & thin crisp frame walls
            CreateWall(parent, name + "_Top", new Vector2(0f, centerY + halfH), new Vector2(BoardWidth + 0.12f, 0.10f), layer, fallbackSquare, mat);
            CreateWall(parent, name + "_Bottom", new Vector2(0f, centerY - halfH), new Vector2(BoardWidth + 0.12f, 0.10f), layer, fallbackSquare, mat);
            CreateWall(parent, name + "_Left", new Vector2(-halfW, centerY), new Vector2(0.10f, height + 0.12f), layer, fallbackSquare, mat);
            CreateWall(parent, name + "_Right", new Vector2(halfW, centerY), new Vector2(0.10f, height + 0.12f), layer, fallbackSquare, mat);
        }

        private static void BuildHazardRamp(
            Transform parent, string name, float centerY, float height, bool isOuterCorner,
            float mirrorX, int layer, Sprite rampSprite, Sprite fallbackSquare, PhysicsMaterial2D mat)
        {
            // Deflects any rebounding ball beneath the cannon muzzle away from the corner (zero corner trapping!)
            float sideSign = (isOuterCorner ? -1f : 1f) * mirrorX;
            float wallX = sideSign * (BoardWidth * 0.5f - 0.05f);
            float innerX = sideSign * (BoardWidth * 0.5f - 1.12f);
            float bottomY = centerY - height * 0.5f + 0.05f;
            float topY = bottomY + 0.68f;

            GameObject rampObj = new GameObject(name);
            rampObj.transform.SetParent(parent, false);
            rampObj.layer = layer;

            EdgeCollider2D edge = rampObj.AddComponent<EdgeCollider2D>();
            edge.points = new[] { new Vector2(wallX, topY), new Vector2(innerX, bottomY) };
            edge.sharedMaterial = mat;

            if (rampSprite != null)
            {
                GameObject vis = new GameObject("Visual");
                vis.transform.SetParent(rampObj.transform, false);
                vis.layer = layer;
                vis.transform.localPosition = new Vector3((wallX + innerX) * 0.5f, (bottomY + topY) * 0.5f, 0f);
                SpriteRenderer sr = vis.AddComponent<SpriteRenderer>();
                sr.sprite = rampSprite;
                sr.sortingOrder = 6;
                Bounds b = rampSprite.bounds;
                float sx = (Mathf.Abs(wallX - innerX) / Mathf.Max(0.01f, b.size.x)) * (sideSign < 0f ? 1f : -1f);
                float sy = (topY - bottomY) / Mathf.Max(0.01f, b.size.y);
                vis.transform.localScale = new Vector3(sx, sy, 1f);
            }
            else
            {
                GameObject bar = new GameObject("VisualFallback");
                bar.transform.SetParent(rampObj.transform, false);
                bar.layer = layer;
                Vector2 mid = new Vector2((wallX + innerX) * 0.5f, (bottomY + topY) * 0.5f);
                Vector2 delta = new Vector2(innerX - wallX, bottomY - topY);
                bar.transform.localPosition = new Vector3(mid.x, mid.y, 0f);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                bar.transform.localScale = new Vector3(delta.magnitude, 0.09f, 1f);
                SpriteRenderer sr = bar.AddComponent<SpriteRenderer>();
                sr.sprite = fallbackSquare;
                sr.color = new Color(0.92f, 0.72f, 0.16f, 0.95f);
                sr.sortingOrder = 6;
            }
        }

        private static Transform BuildCannonVisual(
            Transform parent, string name, Vector2 localPos, int layer,
            Sprite hubSprite, Sprite barrelSprite, Sprite squareSprite, Sprite circleSprite, Color accentColor,
            out Transform outBarrelTransform)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            root.transform.localScale = PlinkoLayout.ArtScale;
            root.layer = layer;

            GameObject pivot = new GameObject("BarrelPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.layer = layer;

            GameObject barrel = new GameObject("Barrel");
            barrel.transform.SetParent(pivot.transform, false);
            barrel.transform.localPosition = new Vector3(0.28f, 0f, 0f);
            barrel.layer = layer;
            outBarrelTransform = barrel.transform;
            SpriteRenderer bSr = barrel.AddComponent<SpriteRenderer>();
            if (barrelSprite != null)
            {
                bSr.sprite = barrelSprite;
                bSr.color = Color.white;
                Bounds b = barrelSprite.bounds;
                barrel.transform.localScale = new Vector3(0.56f / Mathf.Max(0.01f, b.size.x), 0.28f / Mathf.Max(0.01f, b.size.y), 1f);
            }
            else
            {
                bSr.sprite = squareSprite;
                bSr.color = new Color(0.14f, 0.17f, 0.21f, 1f);
                barrel.transform.localScale = new Vector3(0.54f, 0.22f, 1f);
            }
            bSr.sortingOrder = 16;

            GameObject hub = new GameObject("Hub");
            hub.transform.SetParent(root.transform, false);
            hub.layer = layer;
            SpriteRenderer hSr = hub.AddComponent<SpriteRenderer>();
            if (hubSprite != null)
            {
                hSr.sprite = hubSprite;
                hSr.color = Color.white;
                Bounds b = hubSprite.bounds;
                float s = 0.56f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
                hub.transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                hSr.sprite = circleSprite;
                hSr.color = new Color(0.11f, 0.14f, 0.17f, 1f);
                hub.transform.localScale = Vector3.one * 0.54f;

                GameObject dot = new GameObject("Dot");
                dot.transform.SetParent(root.transform, false);
                dot.transform.localScale = Vector3.one * 0.18f;
                dot.layer = layer;
                SpriteRenderer dSr = dot.AddComponent<SpriteRenderer>();
                dSr.sprite = circleSprite;
                dSr.color = Color.Lerp(accentColor, Color.white, 0.65f);
                dSr.sortingOrder = 18;
            }
            hSr.sortingOrder = 17;
            if (hubSprite != null)
            {
                var lens = new GameObject("Lens");
                lens.layer = layer;
                lens.transform.SetParent(root.transform, false);
                lens.transform.localScale = Vector3.one * 0.15f;
                var sr = lens.AddComponent<SpriteRenderer>();
                sr.sprite = circleSprite;
                sr.color = accentColor;
                sr.sortingOrder = 18;
            }

            return pivot.transform;
        }

        private static PlinkoConveyorPegTrack BuildConveyorArcTrack(
            Transform parent, string trackName, string pegPrefix, int pegCount,
            float xStart, float xEnd, float levelY, float archHeight,
            float loopSpeed, float spinDegPerSec, float mirrorX, int layer,
            Sprite pegSprite, Sprite fallbackSquare, PhysicsMaterial2D mat,
            Action<Vector3> onPegHit)
        {
            GameObject trackObj = new GameObject(trackName);
            trackObj.transform.SetParent(parent, false);
            trackObj.layer = layer;

            PlinkoConveyorPegTrack track = trackObj.AddComponent<PlinkoConveyorPegTrack>();
            track.ConfigureAndBuild(
                pegPrefix, pegCount, xStart, xEnd, levelY - archHeight, archHeight,
                loopSpeed, spinDegPerSec, mirrorX, layer,
                pegSprite, fallbackSquare, mat, onPegHit);
            return track;
        }

        private static void BuildUpperSlots(
            Transform parent, float mirrorX, int layer, Sprite sprite, PhysicsMaterial2D mat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit,
            Vector2[] outLabelLocalPositions)
        {
            float halfW = BoardWidth * 0.5f;
            float slotY = UpperCenterY - UpperHeight * 0.5f + 0.26f;
            PlinkoSlotType[] types = { PlinkoSlotType.Skill, PlinkoSlotType.Split, PlinkoSlotType.Unit };
            Color[] accents =
            {
                new Color(0.24f, 0.62f, 0.94f, 1f),
                new Color(0.95f, 0.68f, 0.18f, 1f),
                new Color(0.28f, 0.78f, 0.46f, 1f)
            };

            for (int i = 0; i < 3; i++)
            {
                float slotW = GetUpperSlotWidth(i);
                float localX = GetUpperSlotCenterLocalX(i) * mirrorX;
                if (outLabelLocalPositions != null && i < outLabelLocalPositions.Length)
                {
                    outLabelLocalPositions[i] = new Vector2(localX, slotY);
                }

                // Clean translucent trigger wash (no garish blue/yellow/green blocks!)
                GameObject slotObj = new GameObject("UpperSlot_" + types[i]);
                slotObj.transform.SetParent(parent, false);
                slotObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                slotObj.transform.localScale = new Vector3(slotW - 0.10f, 0.40f, 1f);
                slotObj.layer = layer;

                SpriteRenderer sr = slotObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(1f, 1f, 1f, 0.18f);
                sr.sortingOrder = 2;

                // Sleek 3px bottom glow accent line that illuminates on ball hit
                GameObject glowBar = new GameObject("GlowBar_" + types[i]);
                glowBar.transform.SetParent(parent, false);
                glowBar.transform.localPosition = new Vector3(localX, UpperCenterY - UpperHeight * 0.5f + 0.08f, 0f);
                glowBar.transform.localScale = new Vector3(slotW - 0.14f, 0.055f, 1f);
                glowBar.layer = layer;
                SpriteRenderer glowSr = glowBar.AddComponent<SpriteRenderer>();
                glowSr.sprite = sprite;
                glowSr.color = Color.clear;
                glowSr.sortingOrder = 4;

                BoxCollider2D col = slotObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;

                PlinkoSlotTrigger trig = slotObj.AddComponent<PlinkoSlotTrigger>();
                trig.ConfigureUpper(types[i], onSlotHit, glowSr, accents[i]);
            }

            // Keep dividers aligned with the same widths as the triggers and labels.
            float skillW = GetUpperSlotWidth(0);
            float splitW = GetUpperSlotWidth(1);
            float divider0X = (-halfW + skillW) * mirrorX;
            float divider1X = (-halfW + skillW + splitW) * mirrorX;
            CreateHairlineDivider(parent, "UpperDivider_0", new Vector2(divider0X, slotY + 0.02f), 0.36f, layer, sprite, mat);
            CreateHairlineDivider(parent, "UpperDivider_1", new Vector2(divider1X, slotY + 0.02f), 0.36f, layer, sprite, mat);
        }

        private static void BuildLowerUnitSlots(
            Transform parent,
            float mirrorX,
            int layer,
            FactionDefinitionSO faction,
            Sprite sprite,
            PhysicsMaterial2D mat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit,
            PlinkoSlotGate[] outGates,
            Vector2[] outLabelLocalPositions)
        {
            float slotW = BoardWidth / 4f;
            float slotY = LowerCenterY - LowerHeight * 0.5f + 0.30f;
            Color accent = faction != null ? faction.themeColor : new Color(0.9f, 0.7f, 0.2f, 1f);

            // Slot 0 (Tier 1) sits innermost (+2.85 * mirrorX); Slot 3 (Tier 4 Boss) sits outermost (-2.85 * mirrorX)
            for (int i = 0; i < 4; i++)
            {
                float localX = ((1.5f - i) * slotW) * mirrorX;
                if (outLabelLocalPositions != null && i < outLabelLocalPositions.Length)
                {
                    outLabelLocalPositions[i] = new Vector2(localX, LowerCenterY - LowerHeight * 0.5f + 0.16f);
                }

                UnitDefinitionSO unitDef = faction != null && faction.roster != null && i < faction.roster.Length
                    ? faction.roster[i]
                    : null;

                GameObject slotObj = new GameObject("UnitSlot_T" + (i + 1));
                slotObj.transform.SetParent(parent, false);
                slotObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                slotObj.transform.localScale = new Vector3(slotW - 0.12f, 0.48f, 1f);
                slotObj.layer = layer;

                SpriteRenderer sr = slotObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(accent.r, accent.g, accent.b, 0.03f);
                sr.sortingOrder = 2;

                GameObject glowBar = new GameObject("UnitGlowBar_T" + (i + 1));
                glowBar.transform.SetParent(parent, false);
                glowBar.transform.localPosition = new Vector3(localX, LowerCenterY - LowerHeight * 0.5f + 0.07f, 0f);
                glowBar.transform.localScale = new Vector3(slotW - 0.16f, 0.05f, 1f);
                glowBar.layer = layer;
                SpriteRenderer glowSr = glowBar.AddComponent<SpriteRenderer>();
                glowSr.sprite = sprite;
                glowSr.color = new Color32(98, 103, 106, 170);
                glowSr.sortingOrder = 4;

                BoxCollider2D triggerCol = slotObj.AddComponent<BoxCollider2D>();
                triggerCol.isTrigger = true;
                PlinkoSlotTrigger trig = slotObj.AddComponent<PlinkoSlotTrigger>();
                trig.ConfigureLower(i, onSlotHit, glowSr, accent);

                // Prefer real transparent-background Spine 3.8 idle full-body standee (1:1 reference video!), fallback to iconSprite
                SpriteRenderer iconSr = null;
                bool createdStandee = false;
                if (unitDef != null && unitDef.spineAnimationMap != null && unitDef.spineAnimationMap.skeletonDataAsset != null
                    && UnitStandeeRegistry.CreateStandee != null)
                {
                    float standeeHeight = i == 3 ? .94f : .95f + i * .068f;
                    bool faceLeft = mirrorX < 0f;
                    GameObject standee = UnitStandeeRegistry.CreateStandee(parent, unitDef, layer, standeeHeight, 5, faceLeft);
                    if (standee != null)
                    {
                        standee.name = "UnitStandee_T" + (i + 1);
                        standee.transform.localScale = Vector3.Scale(standee.transform.localScale, PlinkoLayout.ArtScale);
                        float visualOffset = i == 0 ? -.16f : i == 3 ? .04f : 0f;
                        standee.transform.localPosition = new Vector3(localX + visualOffset * mirrorX, LowerCenterY - LowerHeight * 0.5f + 0.35f, 0f);
                        createdStandee = true;
                    }
                }

                if (!createdStandee)
                {
                    iconSr = CreateUnitSlotPortraitFallback(parent, unitDef, localX, slotY + 0.24f, i, layer, sprite);
                }

                // Slot lock status tracker (physics blocking & frosted curtain are handled uniformly by PlinkoSlidingLockWall!)
                GameObject gateObj = new GameObject("UnitGateState_T" + (i + 1));
                gateObj.transform.SetParent(parent, false);
                gateObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                gateObj.layer = layer;

                PlinkoSlotGate gate = gateObj.AddComponent<PlinkoSlotGate>();
                float unlockSec = unitDef != null ? unitDef.unlockAtSeconds : 0f;
                gate.Initialize(i, unlockSec, null, null, iconSr, null);
                outGates[i] = gate;
            }

            // Ultra-thin bottom dividers between the 4 unit slots
            CreateHairlineDivider(parent, "LowerDivider_0", new Vector2(-slotW * mirrorX, LowerCenterY - LowerHeight * 0.5f + 0.28f), 0.44f, layer, sprite, mat);
            CreateHairlineDivider(parent, "LowerDivider_1", new Vector2(0f, LowerCenterY - LowerHeight * 0.5f + 0.28f), 0.44f, layer, sprite, mat);
            CreateHairlineDivider(parent, "LowerDivider_2", new Vector2(slotW * mirrorX, LowerCenterY - LowerHeight * 0.5f + 0.28f), 0.44f, layer, sprite, mat);
        }

        private static PlinkoSlidingLockWall BuildSlidingLockWall(
            Transform parent, float mirrorX, int layer, FactionDefinitionSO faction,
            Sprite squareSprite, PhysicsMaterial2D mat, Color accentColor)
        {
            float fullUnlockSec = ResolveFullUnlockDuration(faction);
            GameObject wallRoot = new GameObject("LowerSlidingLockWall");
            wallRoot.transform.SetParent(parent, false);
            wallRoot.layer = layer;

            PlinkoSlidingLockWall wall = wallRoot.AddComponent<PlinkoSlidingLockWall>();
            wall.Initialize(mirrorX, BoardWidth, LowerCenterY, LowerHeight, fullUnlockSec, layer, squareSprite, mat, accentColor);
            return wall;
        }

        public static float ResolveFullUnlockDuration(FactionDefinitionSO faction)
        {
            if (faction != null && faction.roster != null)
            {
                float maxSec = 0f;
                for (int i = 0; i < faction.roster.Length; i++)
                {
                    if (faction.roster[i] != null && faction.roster[i].unlockAtSeconds > maxSec)
                    {
                        maxSec = faction.roster[i].unlockAtSeconds;
                    }
                }
                if (maxSec > 0f) return maxSec;
            }
            return DefaultFullUnlockSeconds;
        }

        private static SpriteRenderer CreateUnitSlotPortraitFallback(
            Transform parent, UnitDefinitionSO unitDef, float localX, float localY, int tierIndex, int layer, Sprite fallbackSquare)
        {
            GameObject portrait = new GameObject("UnitPortrait_T" + (tierIndex + 1));
            portrait.transform.SetParent(parent, false);
            portrait.transform.localPosition = new Vector3(localX, localY, 0f);
            portrait.layer = layer;

            SpriteRenderer sr = portrait.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 4;

            if (unitDef != null && unitDef.iconSprite != null)
            {
                sr.sprite = unitDef.iconSprite;
                sr.color = Color.white;
                Bounds b = unitDef.iconSprite.bounds;
                float maxDim = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y));
                float scale = 0.96f / maxDim;
                portrait.transform.localScale = new Vector3(scale, scale, 1f);
            }
            else
            {
                sr.sprite = fallbackSquare;
                sr.color = unitDef != null ? unitDef.placeholderColor : Color.gray;
                float s = 0.48f + tierIndex * 0.08f;
                portrait.transform.localScale = new Vector3(s, s * 1.15f, 1f);
            }

            portrait.transform.localScale = Vector3.Scale(portrait.transform.localScale, PlinkoLayout.ArtScale);
            return sr;
        }

        private static void CreateHairlineDivider(Transform parent, string name, Vector2 pos, float height, int layer, Sprite sprite, PhysicsMaterial2D mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(0.045f, height, 1f);
            go.layer = layer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(0.55f, 0.60f, 0.65f, 0.80f);
            sr.sortingOrder = 6;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.sharedMaterial = mat;
        }

        private static void CreateWall(Transform parent, string name, Vector2 pos, Vector2 size, int layer, Sprite sprite, PhysicsMaterial2D mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.layer = layer;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color32(23, 26, 29, 255);
            sr.sortingOrder = 6;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.sharedMaterial = mat;
        }

        private static Sprite GetSharedSquareSprite()
        {
            if (_sharedSquareSprite != null) return _sharedSquareSprite;

            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[16];
            for (int i = 0; i < 16; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            _sharedSquareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            return _sharedSquareSprite;
        }

        private static Sprite GetSharedCircleSprite()
        {
            if (_sharedCircleSprite != null) return _sharedCircleSprite;

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r;
                    float dy = y + 0.5f - r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((r - dist) * 1.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            _sharedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _sharedCircleSprite;
        }
    }
}
