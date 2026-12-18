using System;
using UnityEngine;
using ArknightsPlinko.Data;

namespace ArknightsPlinko.Plinko
{
    public sealed class PlinkoBoardBuildResult
    {
        public Vector2 UpperLauncherLocalPos;
        public Vector2 LowerLauncherLocalPos;
        public PlinkoSlotGate[] UnitGates = new PlinkoSlotGate[4];
    }

    public static class PlinkoBoardGenerator
    {
        public const float BoardWidth = 6.6f;
        public const float UpperCenterY = 2.0f;
        public const float UpperHeight = 2.6f;
        public const float LowerCenterY = -1.6f;
        public const float LowerHeight = 2.6f;

        private static Sprite _sharedSquareSprite;

        public static PlinkoBoardBuildResult Build(
            Transform parent,
            float mirrorX,
            int boardLayer,
            PlinkoBoardConfigSO config,
            FactionDefinitionSO faction,
            PhysicsMaterial2D bounceMat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit)
        {
            Sprite squareSprite = GetSharedSquareSprite();
            PlinkoBoardBuildResult result = new PlinkoBoardBuildResult();

            BuildChamberBox(parent, "UpperChamber", UpperCenterY, UpperHeight, boardLayer, squareSprite, bounceMat);
            BuildPegGrid(parent, "UpperPeg", UpperCenterY + 0.72f, 1.15f, config.upperPegRows, config.upperPegCols, 0.72f, 0.48f, mirrorX, boardLayer, squareSprite, bounceMat);
            BuildUpperSlots(parent, mirrorX, boardLayer, squareSprite, onSlotHit);
            result.UpperLauncherLocalPos = new Vector2(-3.0f * mirrorX, UpperCenterY + 0.92f);

            BuildChamberBox(parent, "LowerChamber", LowerCenterY, LowerHeight, boardLayer, squareSprite, bounceMat);
            BuildPegGrid(parent, "LowerPeg", LowerCenterY + 0.78f, 0.72f, config.lowerPegRows, config.lowerPegCols, 0.78f, 0.50f, mirrorX, boardLayer, squareSprite, bounceMat);
            BuildLowerUnitSlots(parent, mirrorX, boardLayer, faction, squareSprite, bounceMat, onSlotHit, result.UnitGates);
            // Lower cannon sits on inner side (near Tier 1 cheap unit)
            result.LowerLauncherLocalPos = new Vector2(3.0f * mirrorX, LowerCenterY + 0.92f);

            return result;
        }

        private static void BuildChamberBox(Transform parent, string name, float centerY, float height, int layer, Sprite sprite, PhysicsMaterial2D mat)
        {
            float halfW = BoardWidth * 0.5f;
            float halfH = height * 0.5f;
            CreateWall(parent, name + "_Top", new Vector2(0f, centerY + halfH), new Vector2(BoardWidth + 0.2f, 0.16f), layer, sprite, mat);
            CreateWall(parent, name + "_Bottom", new Vector2(0f, centerY - halfH), new Vector2(BoardWidth + 0.2f, 0.16f), layer, sprite, mat);
            CreateWall(parent, name + "_Left", new Vector2(-halfW, centerY), new Vector2(0.16f, height + 0.2f), layer, sprite, mat);
            CreateWall(parent, name + "_Right", new Vector2(halfW, centerY), new Vector2(0.16f, height + 0.2f), layer, sprite, mat);
        }

        private static void BuildPegGrid(
            Transform parent,
            string prefix,
            float topY,
            float availableHeight,
            int rows,
            int cols,
            float spacingX,
            float spacingY,
            float mirrorX,
            int layer,
            Sprite sprite,
            PhysicsMaterial2D mat)
        {
            float maxSpacingX = cols > 1 ? (BoardWidth - 1.1f) / (cols - 1) : 0f;
            float effSpacingX = cols > 1 ? Mathf.Min(spacingX, maxSpacingX) : 0f;
            float maxSpacingY = rows > 1 ? availableHeight / (rows - 1) : 0f;
            float effSpacingY = rows > 1 ? Mathf.Min(spacingY, maxSpacingY) : 0f;

            for (int r = 0; r < rows; r++)
            {
                int rowCols = r % 2 == 0 ? cols : Mathf.Max(2, cols - 1);
                float totalW = (rowCols - 1) * effSpacingX;
                for (int c = 0; c < rowCols; c++)
                {
                    float x = (-totalW * 0.5f + c * effSpacingX) * mirrorX;
                    float y = topY - r * effSpacingY;
                    GameObject peg = new GameObject(prefix + "_" + r + "_" + c);
                    peg.transform.SetParent(parent, false);
                    peg.transform.localPosition = new Vector3(x, y, 0f);
                    peg.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    peg.transform.localScale = Vector3.one * 0.22f;
                    peg.layer = layer;

                    SpriteRenderer sr = peg.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.color = new Color(0.24f, 0.30f, 0.35f, 1f);
                    sr.sortingOrder = 5;

                    BoxCollider2D col = peg.AddComponent<BoxCollider2D>();
                    col.sharedMaterial = mat;
                }
            }
        }

        private static void BuildUpperSlots(Transform parent, float mirrorX, int layer, Sprite sprite, Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit)
        {
            float slotW = BoardWidth / 3f;
            float slotY = UpperCenterY - UpperHeight * 0.5f + 0.32f;
            PlinkoSlotType[] types = { PlinkoSlotType.Skill, PlinkoSlotType.Split, PlinkoSlotType.Unit };
            Color[] colors =
            {
                new Color(0.25f, 0.52f, 0.85f, 0.35f),
                new Color(0.85f, 0.65f, 0.20f, 0.35f),
                new Color(0.32f, 0.72f, 0.42f, 0.35f)
            };

            for (int i = 0; i < 3; i++)
            {
                float localX = (-slotW + i * slotW) * mirrorX;
                GameObject slotObj = new GameObject("UpperSlot_" + types[i]);
                slotObj.transform.SetParent(parent, false);
                slotObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                slotObj.layer = layer;

                SpriteRenderer sr = slotObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = colors[i];
                slotObj.transform.localScale = new Vector3(slotW - 0.12f, 0.48f, 1f);
                sr.sortingOrder = 2;

                BoxCollider2D col = slotObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;

                PlinkoSlotTrigger trig = slotObj.AddComponent<PlinkoSlotTrigger>();
                trig.ConfigureUpper(types[i], onSlotHit);
            }
        }

        private static void BuildLowerUnitSlots(
            Transform parent,
            float mirrorX,
            int layer,
            FactionDefinitionSO faction,
            Sprite sprite,
            PhysicsMaterial2D mat,
            Action<PlinkoSlotTrigger, PlinkoBallAgent> onSlotHit,
            PlinkoSlotGate[] outGates)
        {
            float slotW = BoardWidth / 4f;
            float slotY = LowerCenterY - LowerHeight * 0.5f + 0.36f;

            // Slot 0 (Tier 1) sits closest to inner cannon (+2.475 * mirrorX); Slot 3 (Tier 4) sits outermost (-2.475 * mirrorX)
            for (int i = 0; i < 4; i++)
            {
                float localX = ((1.5f - i) * slotW) * mirrorX;
                GameObject slotObj = new GameObject("UnitSlot_T" + (i + 1));
                slotObj.transform.SetParent(parent, false);
                slotObj.transform.localPosition = new Vector3(localX, slotY, 0f);
                slotObj.layer = layer;

                SpriteRenderer sr = slotObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(0.18f, 0.22f, 0.26f, 0.65f);
                slotObj.transform.localScale = new Vector3(slotW - 0.12f, 0.55f, 1f);
                sr.sortingOrder = 2;

                BoxCollider2D triggerCol = slotObj.AddComponent<BoxCollider2D>();
                triggerCol.isTrigger = true;
                PlinkoSlotTrigger trig = slotObj.AddComponent<PlinkoSlotTrigger>();
                trig.ConfigureLower(i, onSlotHit);

                // Continuous monotonically descending ramp across adjacent locked gates (outer i=3 -> inner i=0)
                // Keep gateObj at Vector3.one scale so EdgeCollider2D points are unstretched; place visual on child.
                GameObject gateObj = new GameObject("LockGate_T" + (i + 1));
                gateObj.transform.SetParent(parent, false);
                gateObj.transform.localPosition = new Vector3(localX, slotY + 0.34f, 0f);
                gateObj.transform.localScale = Vector3.one;
                gateObj.layer = layer;

                Vector2 outerPt = new Vector2(-slotW * 0.50f * mirrorX, (i + 1) * 0.08f);
                Vector2 innerPt = new Vector2(slotW * 0.50f * mirrorX, i * 0.08f);

                EdgeCollider2D blocker = gateObj.AddComponent<EdgeCollider2D>();
                blocker.points = new[] { outerPt, innerPt };
                blocker.sharedMaterial = mat;

                Vector2 midpoint = (outerPt + innerPt) * 0.5f;
                Vector2 delta = innerPt - outerPt;
                float slopeAngleDeg = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

                GameObject overlayGo = new GameObject("LockOverlay");
                overlayGo.transform.SetParent(gateObj.transform, false);
                overlayGo.transform.localPosition = new Vector3(midpoint.x, midpoint.y, 0f);
                overlayGo.transform.localRotation = Quaternion.Euler(0f, 0f, slopeAngleDeg);
                overlayGo.transform.localScale = new Vector3(delta.magnitude, 0.10f, 1f);
                overlayGo.layer = layer;
                SpriteRenderer overlay = overlayGo.AddComponent<SpriteRenderer>();
                overlay.sprite = sprite;
                overlay.color = new Color(0.1f, 0.1f, 0.12f, 0.72f);
                overlay.sortingOrder = 6;

                PlinkoSlotGate gate = gateObj.AddComponent<PlinkoSlotGate>();
                float unlockSec = faction != null && faction.roster != null && i < faction.roster.Length && faction.roster[i] != null
                    ? faction.roster[i].unlockAtSeconds
                    : 0f;
                gate.Initialize(i, unlockSec, blocker, overlay);
                outGates[i] = gate;
            }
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
            sr.color = new Color(0.15f, 0.18f, 0.21f, 1f);
            sr.sortingOrder = 4;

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
    }
}
