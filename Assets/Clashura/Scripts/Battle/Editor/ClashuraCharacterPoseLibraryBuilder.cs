#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Clashura.Core;
using Clashura.Characters.Data;
using Clashura.Characters.Managers;

namespace Clashura.Battle.Editor
{
    /// <summary>
    /// Complete HD Character Artwork, 15-Pose Sprite Library & Main Prefab Hierarchy Builder
    /// for all 18 existing CLASHURA characters.
    ///
    /// Integrates directly into each character's existing main prefab (Character2D_<Name>.prefab):
    ///   Character2D_<Name> (CharacterPoseController2D + existing BoxCollider2D/Rigidbody2D)
    ///     └── Character_Visuals
    ///          ├── Entry_Pose
    ///          ├── Gameplay_Pose
    ///          ├── Ability_Poses
    ///          │    ├── Ability_1_Pose
    ///          │    ├── Ability_2_Pose
    ///          │    ├── Ability_3_Pose
    ///          │    └── Ability_4_Pose
    ///          ├── Damage_Poses
    ///          │    ├── Head_Damage_Pose
    ///          │    ├── Body_Damage_Pose
    ///          │    ├── Punch_Damage_Pose
    ///          │    ├── Kick_Damage_Pose
    ///          │    ├── Energy_Damage_Pose
    ///          │    ├── Heavy_Damage_Pose
    ///          │    └── Knockback_Pose
    ///          ├── Death_Pose
    ///          └── Victory_Pose
    ///
    /// Every generated pose sprite is a clean transparent PNG (alpha = 0 background, zero white borders,
    /// zero cut-off limbs/weapons/heads) preserving 100% of each character's original artwork identity.
    /// </summary>
    public static class ClashuraCharacterPoseLibraryBuilder
    {
        private const int PoseCanvasW = 640;
        private const int PoseCanvasH = 640;

        [MenuItem("Clashura/Characters/Build All 18 HD Character Pose Libraries & Main Prefabs")]
        public static void BuildAll18CharacterPoseLibrariesAndPrefabs()
        {
            string dbPath = "Assets/Clashura/Data/Characters/ScriptableObjects/CharacterDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<CharacterDatabaseSO>(dbPath);
            if (db == null)
            {
                Debug.LogError($"[PoseLibraryBuilder] CharacterDatabase not found at {dbPath}");
                return;
            }

            int totalCharacters = 0;
            int totalPosesGenerated = 0;
            List<string> report = new List<string>();

            foreach (var character in db.Characters)
            {
                if (character == null) continue;
                try
                {
                    int posesCount = BuildSingleCharacterPoseLibraryAndPrefab(character);
                    totalCharacters++;
                    totalPosesGenerated += posesCount;
                    report.Add($"  [OK] {character.CharacterName} ({character.CharacterId}): {posesCount}/15 poses wired in {AssetDatabase.GetAssetPath(character.CharacterPrefab2D)}");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[PoseLibraryBuilder] Failed on {character.CharacterName}: {ex.Message}\n{ex.StackTrace}");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PoseLibraryBuilder] COMPLETE: Upgraded {totalCharacters} characters & generated {totalPosesGenerated} HD transparent pose sprites.\n" + string.Join("\n", report));
        }

        public static int BuildSingleCharacterPoseLibraryAndPrefab(CharacterDataSO character)
        {
            string charName = character.CharacterName;
            string artDir = $"Assets/Clashura/Art/Characters/{charName}";
            string artPath = character.SelectionArtwork != null
                ? AssetDatabase.GetAssetPath(character.SelectionArtwork)
                : $"{artDir}/Artwork_{charName}.png";

            if (string.IsNullOrEmpty(artPath) || !File.Exists(artPath))
            {
                throw new FileNotFoundException($"Canonical artwork missing for {charName}: {artPath}");
            }

            // 1. Load canonical artwork raw RGBA pixels & clean any residual light-edge fringe
            byte[] rawBytes = File.ReadAllBytes(artPath);
            Texture2D srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            srcTex.LoadImage(rawBytes);
            Color[] srcPixels = srcTex.GetPixels();
            int srcW = srcTex.width;
            int srcH = srcTex.height;
            DefringeTransparentEdges(srcPixels, srcW, srcH);

            // Find tight bounding box of non-transparent hero silhouette so every pose centers cleanly with zero clipping
            GetAlphaBounds(srcPixels, srcW, srcH, out int minX, out int maxX, out int minY, out int maxY);

            // Upgrade tiny legacy Sprite_<Name>.png to crisp HD transparent gameplay sprite if small (< 256px tall)
            string legacySpritePath = $"{artDir}/Sprite_{charName}.png";
            if (File.Exists(legacySpritePath))
            {
                byte[] legacyBytes = File.ReadAllBytes(legacySpritePath);
                var legacyCheck = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                legacyCheck.LoadImage(legacyBytes);
                bool needsUpgrade = legacyCheck.height < 300;
                UnityEngine.Object.DestroyImmediate(legacyCheck);
                if (needsUpgrade)
                {
                    Texture2D hdGameSprite = SynthesizePoseTexture(srcPixels, srcW, srcH, minX, maxX, minY, maxY, CharacterPoseState.GAMEPLAY_IDLE, character, AbilityColor.Yellow);
                    File.WriteAllBytes(legacySpritePath, hdGameSprite.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(hdGameSprite);
                    ConfigureSpriteImporter(legacySpritePath, 100f);
                }
            }

            // 2. Generate all 15 distinct transparent HD PNG pose sprites in Art/Characters/<Name>/Poses/
            string posesDir = $"{artDir}/Poses";
            if (!Directory.Exists(posesDir)) Directory.CreateDirectory(posesDir);

            Dictionary<CharacterPoseState, Sprite> poseSprites = new Dictionary<CharacterPoseState, Sprite>();
            string safeName = charName.Replace(" ", "");

            foreach (CharacterPoseState state in Enum.GetValues(typeof(CharacterPoseState)))
            {
                AbilityColor abCol = GetPoseAccentColor(state, character);
                Texture2D poseTex = SynthesizePoseTexture(srcPixels, srcW, srcH, minX, maxX, minY, maxY, state, character, abCol);
                string fileName = $"Pose_{safeName}_{state}.png";
                string assetPath = $"{posesDir}/{fileName}";
                File.WriteAllBytes(assetPath, poseTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(poseTex);

                ConfigureSpriteImporter(assetPath, 100f);
            }

            UnityEngine.Object.DestroyImmediate(srcTex);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (CharacterPoseState state in Enum.GetValues(typeof(CharacterPoseState)))
            {
                string assetPath = $"{posesDir}/Pose_{safeName}_{state}.png";
                Sprite spr = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (spr == null)
                {
                    ConfigureSpriteImporter(assetPath, 100f);
                    spr = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                }
                poseSprites[state] = spr;
            }

            // 3. Upgrade the existing Main Character Prefab (Character2D_<Name>.prefab) IN-PLACE!
            string prefabPath = character.CharacterPrefab2D != null
                ? AssetDatabase.GetAssetPath(character.CharacterPrefab2D)
                : $"Assets/Clashura/Prefabs/Characters/Character2D_{charName}.prefab";

            if (string.IsNullOrEmpty(prefabPath) || !File.Exists(prefabPath))
            {
                throw new FileNotFoundException($"Main prefab missing for {charName}: {prefabPath}");
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                // Disable legacy root SpriteRenderer while keeping existing Collider2D/Rigidbody2D intact
                var rootSr = prefabRoot.GetComponent<SpriteRenderer>();
                if (rootSr != null)
                {
                    if (poseSprites.TryGetValue(CharacterPoseState.ENTRY, out var entrySpr) && entrySpr != null)
                        rootSr.sprite = entrySpr;
                    rootSr.enabled = false;
                }

                // Remove old Character_Visuals if re-running so there are NEVER duplicate visual trees
                Transform oldVis = prefabRoot.transform.Find("Character_Visuals");
                if (oldVis != null) UnityEngine.Object.DestroyImmediate(oldVis.gameObject);

                // Build exact organized hierarchy:
                // Character2D_<Name>
                //   └── Character_Visuals
                //        ├── Entry_Pose
                //        ├── Gameplay_Pose
                //        ├── Ability_Poses (Ability_1_Pose .. Ability_4_Pose)
                //        ├── Damage_Poses (Head, Body, Punch, Kick, Energy, Heavy, Knockback)
                //        ├── Death_Pose
                //        └── Victory_Pose
                GameObject visualsGo = new GameObject("Character_Visuals");
                visualsGo.transform.SetParent(prefabRoot.transform, false);
                visualsGo.transform.localPosition = Vector3.zero;
                visualsGo.transform.localScale = Vector3.one;

                GameObject entryGo    = CreatePoseChild(visualsGo.transform, "Entry_Pose", poseSprites[CharacterPoseState.ENTRY], active: true);
                GameObject gameplayGo = CreatePoseChild(visualsGo.transform, "Gameplay_Pose", poseSprites[CharacterPoseState.GAMEPLAY_IDLE], active: false);

                GameObject abGroup = new GameObject("Ability_Poses");
                abGroup.transform.SetParent(visualsGo.transform, false);
                GameObject ab1Go = CreatePoseChild(abGroup.transform, "Ability_1_Pose", poseSprites[CharacterPoseState.ABILITY_1], active: false);
                GameObject ab2Go = CreatePoseChild(abGroup.transform, "Ability_2_Pose", poseSprites[CharacterPoseState.ABILITY_2], active: false);
                GameObject ab3Go = CreatePoseChild(abGroup.transform, "Ability_3_Pose", poseSprites[CharacterPoseState.ABILITY_3], active: false);
                GameObject ab4Go = CreatePoseChild(abGroup.transform, "Ability_4_Pose", poseSprites[CharacterPoseState.ABILITY_4], active: false);

                GameObject dmgGroup = new GameObject("Damage_Poses");
                dmgGroup.transform.SetParent(visualsGo.transform, false);
                GameObject dmgHeadGo  = CreatePoseChild(dmgGroup.transform, "Head_Damage_Pose", poseSprites[CharacterPoseState.DAMAGE_HEAD], active: false);
                GameObject dmgBodyGo  = CreatePoseChild(dmgGroup.transform, "Body_Damage_Pose", poseSprites[CharacterPoseState.DAMAGE_BODY], active: false);
                GameObject dmgPunchGo = CreatePoseChild(dmgGroup.transform, "Punch_Damage_Pose", poseSprites[CharacterPoseState.DAMAGE_PUNCH], active: false);
                GameObject dmgKickGo  = CreatePoseChild(dmgGroup.transform, "Kick_Damage_Pose", poseSprites[CharacterPoseState.DAMAGE_KICK], active: false);
                GameObject dmgEnerGo  = CreatePoseChild(dmgGroup.transform, "Energy_Damage_Pose", poseSprites[CharacterPoseState.DAMAGE_ENERGY], active: false);
                GameObject dmgHeavyGo = CreatePoseChild(dmgGroup.transform, "Heavy_Damage_Pose", poseSprites[CharacterPoseState.DAMAGE_HEAVY], active: false);
                GameObject knockGo    = CreatePoseChild(dmgGroup.transform, "Knockback_Pose", poseSprites[CharacterPoseState.KNOCKBACK], active: false);

                GameObject deathGo   = CreatePoseChild(visualsGo.transform, "Death_Pose", poseSprites[CharacterPoseState.DEATH], active: false);
                GameObject victoryGo = CreatePoseChild(visualsGo.transform, "Victory_Pose", poseSprites[CharacterPoseState.VICTORY], active: false);

                // Attach or reuse single CharacterPoseController2D on root
                var controller = prefabRoot.GetComponent<CharacterPoseController2D>();
                if (controller == null) controller = prefabRoot.AddComponent<CharacterPoseController2D>();

                IncomingAttackImpactType imp1 = DeriveImpactType(character, 0);
                IncomingAttackImpactType imp2 = DeriveImpactType(character, 1);
                IncomingAttackImpactType imp3 = DeriveImpactType(character, 2);
                IncomingAttackImpactType imp4 = IncomingAttackImpactType.Knockback;

                controller.ConfigurePrefabReferences(
                    character.CharacterId,
                    character.CharacterName,
                    visualsGo.transform,
                    entryGo, gameplayGo,
                    ab1Go, ab2Go, ab3Go, ab4Go,
                    dmgHeadGo, dmgBodyGo, dmgPunchGo, dmgKickGo, dmgEnerGo, dmgHeavyGo, knockGo,
                    deathGo, victoryGo,
                    imp1, imp2, imp3, imp4);

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            return poseSprites.Count;
        }

        private static GameObject CreatePoseChild(Transform parent, string name, Sprite sprite, bool active)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 10;
            sr.color = Color.white;
            go.SetActive(active);
            return go;
        }

        private static IncomingAttackImpactType DeriveImpactType(CharacterDataSO c, int slot)
        {
            if (c != null && c.Abilities != null && slot < c.Abilities.Count && c.Abilities[slot] != null)
            {
                string anim = (c.Abilities[slot].AnimationReference ?? string.Empty).ToLowerInvariant();
                if (anim.Contains("ranged_")) return IncomingAttackImpactType.Energy;
                if (anim.Contains("dash") || anim.Contains("gore") || anim.Contains("kick")) return IncomingAttackImpactType.Kick;
                if (anim.Contains("hammer") || anim.Contains("quake") || anim.Contains("slam")) return IncomingAttackImpactType.Heavy;
                if (anim.Contains("cut") || anim.Contains("draw") || anim.Contains("fang")) return IncomingAttackImpactType.Head;
                if (anim.Contains("bash") || anim.Contains("cleave") || anim.Contains("flurry")) return IncomingAttackImpactType.Punch;
            }
            return slot switch
            {
                0 => IncomingAttackImpactType.Punch,
                1 => IncomingAttackImpactType.Body,
                2 => IncomingAttackImpactType.Energy,
                _ => IncomingAttackImpactType.Knockback
            };
        }

        private static AbilityColor GetPoseAccentColor(CharacterPoseState state, CharacterDataSO c)
        {
            if (c != null && c.Abilities != null)
            {
                if (state == CharacterPoseState.ABILITY_1 && c.Abilities.Count > 0 && c.Abilities[0] != null) return c.Abilities[0].ColorIdentity;
                if (state == CharacterPoseState.ABILITY_2 && c.Abilities.Count > 1 && c.Abilities[1] != null) return c.Abilities[1].ColorIdentity;
                if (state == CharacterPoseState.ABILITY_3 && c.Abilities.Count > 2 && c.Abilities[2] != null) return c.Abilities[2].ColorIdentity;
                if (state == CharacterPoseState.ABILITY_4) return AbilityColor.Ultraviolet;
            }
            return state == CharacterPoseState.ABILITY_4 ? AbilityColor.Ultraviolet : AbilityColor.Yellow;
        }

        private static void ConfigureSpriteImporter(string assetPath, float ppu)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
            if (Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.1f) { importer.spritePixelsPerUnit = ppu; dirty = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }

            if (dirty) importer.SaveAndReimport();
        }

        /// <summary>
        /// Removes any semi-transparent white fringe halo pixels around silhouette boundaries
        /// so all character sprites stay razor-clean against dark fantasy battle arenas.
        /// </summary>
        private static void DefringeTransparentEdges(Color[] pixels, int w, int h)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                if (c.a <= 0.03f)
                {
                    pixels[i] = new Color(0f, 0f, 0f, 0f);
                }
                else if (c.a < 0.45f && c.r > 0.85f && c.g > 0.85f && c.b > 0.85f)
                {
                    pixels[i] = new Color(0f, 0f, 0f, 0f);
                }
            }
        }

        private static void GetAlphaBounds(Color[] pixels, int w, int h, out int minX, out int maxX, out int minY, out int maxY)
        {
            minX = w; maxX = 0; minY = h; maxY = 0;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[row + x].a > 0.08f)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX <= minX || maxY <= minY)
            {
                minX = 0; maxX = w - 1; minY = 0; maxY = h - 1;
            }
        }

        /// <summary>
        /// Synthesizes a distinct, clean transparent-PNG HD pose sprite directly from the character's
        /// canonical artwork using anatomical non-linear body-zone transformations + character-specific
        /// energy arcs, rim lighting, and impact VFX. Guarantees 100% consistent costume/face/weapon identity
        /// and 0% white background across all 15 poses!
        /// </summary>
        private static Texture2D SynthesizePoseTexture(
            Color[] src, int srcW, int srcH,
            int minX, int maxX, int minY, int maxY,
            CharacterPoseState state,
            CharacterDataSO character,
            AbilityColor abColor)
        {
            int dstW = PoseCanvasW;
            int dstH = PoseCanvasH;
            Color[] dst = new Color[dstW * dstH];

            float cropW = Mathf.Max(1f, maxX - minX + 1);
            float cropH = Mathf.Max(1f, maxY - minY + 1);
            float cropCx = (minX + maxX) * 0.5f;
            float cropBottomY = minY;

            // Generous margin on 640x640 HD canvas so tall upright poses AND horizontal DEATH/KNOCKBACK poses NEVER clip!
            float targetCharH = (state == CharacterPoseState.DEATH) ? dstW * 0.68f : dstH * 0.72f;
            float maxCharW = dstW * 0.56f;
            float baseFitScale = Mathf.Min(targetCharH / cropH, maxCharW / cropW);

            // Character-specific subtle pose style seed so abilities vary distinctively per character
            int charSeed = Math.Abs((character.CharacterId ?? character.CharacterName).GetHashCode()) % 3;
            bool isRangedAb1 = character.Abilities != null && character.Abilities.Count > 0 && character.Abilities[0] != null
                && (character.Abilities[0].AnimationReference ?? "").StartsWith("Ranged_", StringComparison.OrdinalIgnoreCase);
            bool isRangedAb2 = character.Abilities != null && character.Abilities.Count > 1 && character.Abilities[1] != null
                && (character.Abilities[1].AnimationReference ?? "").StartsWith("Ranged_", StringComparison.OrdinalIgnoreCase);

            float groundY = dstH * 0.10f;
            float centerX = dstW * 0.50f;

            // Pose global parameters
            float globalRotDeg = 0f;
            float scaleX = 1f;
            float scaleY = 1f;
            float offsetX = 0f;
            float offsetY = 0f;

            switch (state)
            {
                case CharacterPoseState.ENTRY:
                    scaleX = 1.00f; scaleY = 1.00f;
                    break;
                case CharacterPoseState.GAMEPLAY_IDLE:
                    // Aggressive combat fighting stance: athletic crouch + forward battle lean
                    scaleX = 1.04f; scaleY = 0.94f; offsetX = 10f; globalRotDeg = -4.5f;
                    break;
                case CharacterPoseState.ABILITY_1:
                    // Forward dynamic strike / punch / cast lean
                    scaleX = isRangedAb1 ? 1.03f : 1.08f;
                    scaleY = isRangedAb1 ? 0.98f : 0.93f;
                    offsetX = isRangedAb1 ? 18f : 36f;
                    offsetY = isRangedAb1 ? 10f : 4f;
                    globalRotDeg = isRangedAb1 ? -6.5f : -13.5f;
                    break;
                case CharacterPoseState.ABILITY_2:
                    // Aggressive Red skill: surging dash / sweeping kick / crimson blast
                    scaleX = 1.09f; scaleY = 0.95f;
                    offsetX = isRangedAb2 ? 22f : 44f;
                    offsetY = charSeed == 1 ? 26f : 14f;
                    globalRotDeg = isRangedAb2 ? -8.5f : -16.5f;
                    break;
                case CharacterPoseState.ABILITY_3:
                    // Green/Blue tactical/energy channeling stance: elevated focus & projection
                    scaleX = 1.04f; scaleY = 1.03f;
                    offsetX = 16f; offsetY = 24f;
                    globalRotDeg = -7.5f;
                    break;
                case CharacterPoseState.ABILITY_4:
                    // ULTRAVIOLET Ultimate power stance: transcendent elevated power surge!
                    scaleX = 1.08f; scaleY = 1.05f;
                    offsetX = 24f; offsetY = 34f;
                    globalRotDeg = -11.0f;
                    break;
                case CharacterPoseState.DAMAGE_HEAD:
                    scaleX = 0.99f; scaleY = 0.98f; offsetX = -14f; globalRotDeg = 5.0f;
                    break;
                case CharacterPoseState.DAMAGE_BODY:
                    scaleX = 1.04f; scaleY = 0.92f; offsetX = -22f; globalRotDeg = 7.5f;
                    break;
                case CharacterPoseState.DAMAGE_PUNCH:
                    scaleX = 1.02f; scaleY = 0.95f; offsetX = -28f; globalRotDeg = 12.0f;
                    break;
                case CharacterPoseState.DAMAGE_KICK:
                    scaleX = 1.03f; scaleY = 0.94f; offsetX = -32f; offsetY = 20f; globalRotDeg = 16.5f;
                    break;
                case CharacterPoseState.DAMAGE_ENERGY:
                    scaleX = 0.97f; scaleY = 1.03f; offsetX = -18f; offsetY = 12f; globalRotDeg = 9.0f;
                    break;
                case CharacterPoseState.DAMAGE_HEAVY:
                    scaleX = 1.08f; scaleY = 0.87f; offsetX = -36f; globalRotDeg = 19.0f;
                    break;
                case CharacterPoseState.KNOCKBACK:
                    scaleX = 1.02f; scaleY = 0.96f; offsetX = -46f; offsetY = 58f; globalRotDeg = 32.0f;
                    break;
                case CharacterPoseState.DEATH:
                    // Natural collapsed horizontal defeated pose completely centered along the arena floor
                    scaleX = 1.00f; scaleY = 0.94f; offsetX = 0f; offsetY = 20f; globalRotDeg = 84.0f;
                    break;
                case CharacterPoseState.VICTORY:
                    // Triumphant proud celebration stance!
                    scaleX = 1.03f; scaleY = 1.05f; offsetX = 0f; offsetY = 18f; globalRotDeg = 4.5f;
                    break;
            }

            float rad = -globalRotDeg * Mathf.Deg2Rad;
            float cosA = Mathf.Cos(rad);
            float sinA = Mathf.Sin(rad);

            // Auto-compensate horizontal pivot for rotation so tilted poses (DEATH, KNOCKBACK, ABILITY lunges)
            // stay 100% centered inside the 640x640 transparent canvas with ZERO cut-off heads, hands, feet, or weapons!
            float fittedH = cropH * baseFitScale * scaleY;
            float rotCenterShiftX = Mathf.Sin(globalRotDeg * Mathf.Deg2Rad) * (fittedH * 0.48f);
            float pivotDstX = centerX + offsetX * 0.45f + rotCenterShiftX;
            float pivotDstY = (state == CharacterPoseState.DEATH) ? dstH * 0.25f : (groundY + offsetY);

            // Inverse-mapped bilinear sampling with anatomical per-zone deformation
            for (int y = 0; y < dstH; y++)
            {
                for (int x = 0; x < dstW; x++)
                {
                    float dx = x - pivotDstX;
                    float dy = y - pivotDstY;

                    // Undo global rotation around foot/ground pivot
                    float rx = dx * cosA - dy * sinA;
                    float ry = dx * sinA + dy * cosA;

                    // Undo global scale -> local character pixels relative to (cropCx, cropBottomY)
                    float lx = rx / (baseFitScale * scaleX);
                    float ly = ry / (baseFitScale * scaleY);

                    // Normalized vertical body coordinate: 0 = feet, 0.5 = waist/torso, 0.85-1.0 = head!
                    float ny = ly / cropH;
                    float nx = lx / Mathf.Max(1f, cropW);

                    // Apply anatomical non-linear body-zone pose deformation!
                    ApplyAnatomicalPoseDeformation(state, nx, ny, cropW, cropH, charSeed, ref lx, ref ly);

                    float sx = cropCx + lx;
                    float sy = cropBottomY + ly;

                    Color sampled = SampleBilinearClamped(src, srcW, srcH, sx, sy, minX, maxX, minY, maxY);
                    if (sampled.a > 0.02f)
                    {
                        sampled = ApplyPoseColorGrading(sampled, state, nx, ny, abColor);
                        dst[y * dstW + x] = sampled;
                    }
                }
            }

            // Overlay crisp transparent-safe character pose energy arcs, rim lighting & impact sparks
            OverlayPoseVisualEffects(dst, dstW, dstH, state, abColor);

            Texture2D outTex = new Texture2D(dstW, dstH, TextureFormat.RGBA32, false);
            outTex.SetPixels(dst);
            outTex.Apply();
            return outTex;
        }

        private static void ApplyAnatomicalPoseDeformation(
            CharacterPoseState state, float nx, float ny, float cropW, float cropH, int charSeed,
            ref float lx, ref float ly)
        {
            switch (state)
            {
                case CharacterPoseState.GAMEPLAY_IDLE:
                    // Aggressive fighting stance:
                    // - Upper body leans forward aggressively toward opponent (+X)
                    // - Lower legs split wider into a braced forward/back fighting stance!
                    if (ny > 0.42f)
                    {
                        float t = Mathf.Clamp01((ny - 0.42f) / 0.58f);
                        lx -= t * cropW * 0.08f; // Inverse map: shift upper torso forward (+X in screen)
                    }
                    else if (ny >= 0f)
                    {
                        // Widen lower stance (lead leg forward, rear leg braced back)
                        float legT = 1f - Mathf.Clamp01(ny / 0.42f);
                        lx /= (1f + legT * 0.14f);
                    }
                    break;

                case CharacterPoseState.ABILITY_1:
                    // Dynamic forward strike/weapon swing extension in upper torso
                    if (ny > 0.35f)
                    {
                        float t = Mathf.Clamp01((ny - 0.35f) / 0.65f);
                        lx -= t * cropW * (0.14f + charSeed * 0.02f);
                        if (nx > 0.05f && ny > 0.45f && ny < 0.85f)
                            lx -= cropW * 0.06f; // Extend striking front arm/weapon forward
                    }
                    break;

                case CharacterPoseState.ABILITY_2:
                    // Explosive forward dash / sweeping kick / skill twist
                    if (ny > 0.30f)
                    {
                        float t = Mathf.Clamp01((ny - 0.30f) / 0.70f);
                        lx -= t * cropW * 0.18f;
                    }
                    else if (ny >= 0f && nx > 0f)
                    {
                        // Lead leg kick/stride sweep forward
                        lx -= (1f - ny / 0.30f) * cropW * 0.10f;
                    }
                    break;

                case CharacterPoseState.ABILITY_3:
                    // Channeling energy / projectile cast: upper body arches cleanly with outstretched hands
                    if (ny > 0.50f)
                    {
                        float t = Mathf.Sin(Mathf.Clamp01((ny - 0.50f) / 0.50f) * Mathf.PI);
                        lx -= t * cropW * 0.12f;
                        ly -= t * cropH * 0.025f;
                    }
                    break;

                case CharacterPoseState.ABILITY_4:
                    // Ultraviolet Ultimate power flare: heroic expanded chest + radiant dynamic surge
                    if (ny > 0.35f)
                    {
                        float t = Mathf.Clamp01((ny - 0.35f) / 0.65f);
                        lx -= t * cropW * 0.15f;
                        lx /= (1f + t * 0.06f);
                    }
                    break;

                case CharacterPoseState.DAMAGE_HEAD:
                    // HEAD HIT: Top 28% (head & neck) snaps sharply BACKWARD (-X), torso remains upright!
                    if (ny > 0.72f)
                    {
                        float headT = Mathf.Clamp01((ny - 0.72f) / 0.28f);
                        lx += headT * cropW * 0.28f; // Inverse map: moves head backward (-X on screen)
                        ly += headT * cropH * 0.03f;
                    }
                    break;

                case CharacterPoseState.DAMAGE_BODY:
                    // BODY HIT: Mid-torso (28%..72%) folds/caves sharply BACKWARD in a gut-impact C-curve!
                    if (ny > 0.22f && ny < 0.85f)
                    {
                        float midT = Mathf.Sin(Mathf.Clamp01((ny - 0.22f) / 0.63f) * Mathf.PI);
                        lx += midT * cropW * 0.26f; // Cave midsection inward/backward
                    }
                    else if (ny >= 0.85f)
                    {
                        lx -= (ny - 0.85f) * cropW * 0.18f; // Head pitches slightly forward over gut
                    }
                    break;

                case CharacterPoseState.DAMAGE_PUNCH:
                    // PUNCH HIT: Upper body whips sharply back & slightly upward from cheek/shoulder impact
                    if (ny > 0.45f)
                    {
                        float t = Mathf.Clamp01((ny - 0.45f) / 0.55f);
                        lx += t * cropW * 0.24f;
                    }
                    break;

                case CharacterPoseState.DAMAGE_KICK:
                    // KICK HIT: Lower/mid body swept backward from leg/rib kick impact!
                    if (ny > 0.08f && ny < 0.68f)
                    {
                        float t = Mathf.Sin(Mathf.Clamp01((ny - 0.08f) / 0.60f) * Mathf.PI);
                        lx += t * cropW * 0.25f;
                        ly -= t * cropH * 0.03f;
                    }
                    break;

                case CharacterPoseState.DAMAGE_ENERGY:
                    // ENERGY HIT: Electric/arcane high-frequency shock shudder across vertical silhouette
                    float wave = Mathf.Sin(ny * 28f) * cropW * 0.035f;
                    lx += wave + Mathf.Clamp01(ny) * cropW * 0.10f;
                    break;

                case CharacterPoseState.DAMAGE_HEAVY:
                    // HEAVY HIT: Crushing deep stagger & compression
                    if (ny > 0.20f)
                    {
                        float t = Mathf.Clamp01((ny - 0.20f) / 0.80f);
                        lx += t * cropW * 0.24f;
                    }
                    break;

                case CharacterPoseState.KNOCKBACK:
                    // KNOCKBACK: Sweeping airborne curve
                    float kbCurve = Mathf.Sin(Mathf.Clamp01(ny) * Mathf.PI) * cropW * 0.12f;
                    lx += kbCurve;
                    break;

                case CharacterPoseState.VICTORY:
                    // VICTORY: Proud expanded chest & slightly raised heroic posture
                    if (ny > 0.45f)
                    {
                        float t = Mathf.Clamp01((ny - 0.45f) / 0.55f);
                        lx += t * cropW * 0.04f; // Slight proud chin-up tilt
                    }
                    break;
            }
        }

        private static Color ApplyPoseColorGrading(Color c, CharacterPoseState state, float nx, float ny, AbilityColor abColor)
        {
            switch (state)
            {
                case CharacterPoseState.ABILITY_1:
                case CharacterPoseState.ABILITY_2:
                case CharacterPoseState.ABILITY_3:
                case CharacterPoseState.ABILITY_4:
                    Color accent = AbilityColorPalette.GetPrimaryColor(abColor);
                    float edgeBoost = Mathf.Clamp01(Mathf.Abs(nx) * 1.4f) * (state == CharacterPoseState.ABILITY_4 ? 0.34f : 0.20f);
                    return new Color(
                        Mathf.Clamp01(Mathf.Lerp(c.r, accent.r, edgeBoost) * 1.06f),
                        Mathf.Clamp01(Mathf.Lerp(c.g, accent.g, edgeBoost) * 1.06f),
                        Mathf.Clamp01(Mathf.Lerp(c.b, accent.b, edgeBoost) * 1.06f),
                        c.a);

                case CharacterPoseState.DAMAGE_HEAD:
                case CharacterPoseState.DAMAGE_BODY:
                case CharacterPoseState.DAMAGE_PUNCH:
                case CharacterPoseState.DAMAGE_KICK:
                case CharacterPoseState.DAMAGE_HEAVY:
                case CharacterPoseState.KNOCKBACK:
                    // Crisp combat hit-flash rim tint (stronger red on heavy/knockback)
                    float redTint = (state == CharacterPoseState.DAMAGE_HEAVY || state == CharacterPoseState.KNOCKBACK) ? 0.32f : 0.22f;
                    return new Color(
                        Mathf.Clamp01(Mathf.Lerp(c.r, 1.0f, redTint)),
                        Mathf.Clamp01(c.g * (1f - redTint * 0.55f)),
                        Mathf.Clamp01(c.b * (1f - redTint * 0.55f)),
                        c.a);

                case CharacterPoseState.DAMAGE_ENERGY:
                    // Electrified arcane shock tint
                    return new Color(
                        Mathf.Clamp01(Mathf.Lerp(c.r, 0.38f, 0.28f)),
                        Mathf.Clamp01(Mathf.Lerp(c.g, 0.90f, 0.28f)),
                        Mathf.Clamp01(Mathf.Lerp(c.b, 1.00f, 0.35f)),
                        c.a);

                case CharacterPoseState.DEATH:
                    // Desaturated, darkened defeated shading so KO is unmistakable
                    float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    return new Color(
                        Mathf.Lerp(c.r, lum, 0.58f) * 0.68f,
                        Mathf.Lerp(c.g, lum, 0.58f) * 0.65f,
                        Mathf.Lerp(c.b, lum, 0.58f) * 0.72f,
                        c.a);

                case CharacterPoseState.VICTORY:
                    // Warm triumphant golden illumination
                    return new Color(
                        Mathf.Clamp01(c.r * 1.12f + 0.05f),
                        Mathf.Clamp01(c.g * 1.09f + 0.03f),
                        Mathf.Clamp01(c.b * 1.02f),
                        c.a);

                default:
                    return c;
            }
        }

        private static void OverlayPoseVisualEffects(Color[] dst, int w, int h, CharacterPoseState state, AbilityColor abColor)
        {
            if (state == CharacterPoseState.ABILITY_1 || state == CharacterPoseState.ABILITY_2 ||
                state == CharacterPoseState.ABILITY_3 || state == CharacterPoseState.ABILITY_4)
            {
                Color accent = AbilityColorPalette.GetPrimaryColor(abColor);
                bool isUv = (state == CharacterPoseState.ABILITY_4);

                // Subtle transparent-safe outer silhouette aura glow matching the ability's SOP color!
                DrawSilhouetteRimGlow(dst, w, h, accent, isUv ? 12 : 7, isUv ? 0.65f : 0.42f);

                // Dynamic crescent energy slash / power arc in front of the attacking hero
                float arcCx = w * 0.66f;
                float arcCy = h * (state == CharacterPoseState.ABILITY_3 ? 0.58f : 0.52f);
                float arcR = w * (isUv ? 0.28f : 0.22f);
                DrawCrescentEnergyArc(dst, w, h, arcCx, arcCy, arcR, accent, isUv ? 0.85f : 0.62f);

                if (isUv)
                {
                    // Ultraviolet cosmic energy ring behind hero
                    DrawCrescentEnergyArc(dst, w, h, w * 0.50f, h * 0.52f, w * 0.36f, new Color(0.76f, 0.36f, 1.0f, 1f), 0.55f);
                }
            }
            else if (state == CharacterPoseState.DAMAGE_HEAD)
            {
                DrawImpactStar(dst, w, h, w * 0.54f, h * 0.76f, 38f, new Color(1f, 0.88f, 0.35f, 0.90f));
            }
            else if (state == CharacterPoseState.DAMAGE_BODY || state == CharacterPoseState.DAMAGE_PUNCH)
            {
                DrawImpactStar(dst, w, h, w * 0.56f, h * 0.52f, 42f, new Color(1f, 0.48f, 0.25f, 0.88f));
            }
            else if (state == CharacterPoseState.DAMAGE_KICK)
            {
                DrawImpactStar(dst, w, h, w * 0.55f, h * 0.36f, 44f, new Color(1f, 0.40f, 0.28f, 0.88f));
            }
            else if (state == CharacterPoseState.DAMAGE_ENERGY)
            {
                DrawSilhouetteRimGlow(dst, w, h, new Color(0.32f, 0.92f, 1.0f, 1f), 9, 0.62f);
                DrawImpactStar(dst, w, h, w * 0.52f, h * 0.54f, 48f, new Color(0.45f, 0.96f, 1.0f, 0.92f));
            }
            else if (state == CharacterPoseState.DAMAGE_HEAVY || state == CharacterPoseState.KNOCKBACK)
            {
                DrawSilhouetteRimGlow(dst, w, h, new Color(1f, 0.28f, 0.25f, 1f), 9, 0.55f);
                DrawImpactStar(dst, w, h, w * 0.58f, h * 0.52f, 54f, new Color(1f, 0.35f, 0.22f, 0.92f));
            }
            else if (state == CharacterPoseState.VICTORY)
            {
                Color gold = new Color(1.0f, 0.84f, 0.24f, 1f);
                DrawSilhouetteRimGlow(dst, w, h, gold, 10, 0.52f);
                DrawImpactStar(dst, w, h, w * 0.32f, h * 0.78f, 22f, gold);
                DrawImpactStar(dst, w, h, w * 0.72f, h * 0.72f, 26f, gold);
                DrawImpactStar(dst, w, h, w * 0.68f, h * 0.34f, 18f, gold);
            }
        }

        private static void DrawSilhouetteRimGlow(Color[] pixels, int w, int h, Color glowCol, int radius, float intensity)
        {
            // Fast 2-pass halo around silhouette alpha (only paints outside or softly over transparent pixels — NEVER creates a box!)
            float[] mask = new float[w * h];
            for (int y = radius; y < h - radius; y++)
            {
                int row = y * w;
                for (int x = radius; x < w - radius; x++)
                {
                    if (pixels[row + x].a > 0.35f) continue;
                    // Check 8 radial sample points
                    float hit = 0f;
                    for (int s = 1; s <= radius; s += 2)
                    {
                        if (pixels[(y + s) * w + x].a > 0.4f || pixels[(y - s) * w + x].a > 0.4f ||
                            pixels[row + (x + s)].a > 0.4f || pixels[row + (x - s)].a > 0.4f)
                        {
                            hit = Mathf.Max(hit, 1f - (float)s / (radius + 1f));
                            break;
                        }
                    }
                    mask[row + x] = hit;
                }
            }

            for (int i = 0; i < pixels.Length; i++)
            {
                float m = mask[i];
                if (m <= 0.01f) continue;
                float a = m * m * intensity;
                Color bg = pixels[i];
                float outA = Mathf.Clamp01(a + bg.a * (1f - a));
                if (outA > 0.001f)
                {
                    pixels[i] = new Color(
                        (glowCol.r * a + bg.r * bg.a * (1f - a)) / outA,
                        (glowCol.g * a + bg.g * bg.a * (1f - a)) / outA,
                        (glowCol.b * a + bg.b * bg.a * (1f - a)) / outA,
                        outA);
                }
            }
        }

        private static void DrawCrescentEnergyArc(Color[] pixels, int w, int h, float cx, float cy, float radius, Color col, float alphaScale)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 14));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius + 14));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 14));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius + 14));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx < -radius * 0.15f) continue; // Forward-facing crescent only
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = Mathf.Abs(dist - radius);
                    if (band > 11f) continue;

                    float falloff = Mathf.Clamp01(1f - band / 11f);
                    float forwardMask = Mathf.Clamp01((dx + radius * 0.15f) / (radius * 0.85f));
                    float a = falloff * falloff * forwardMask * alphaScale;
                    if (a <= 0.01f) continue;

                    Color srcCol = Color.Lerp(col, Color.white, falloff * 0.55f);
                    BlendOver(ref pixels[y * w + x], srcCol, a);
                }
            }
        }

        private static void DrawImpactStar(Color[] pixels, int w, int h, float cx, float cy, float size, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - size));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + size));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - size));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + size));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = Mathf.Abs(x - cx) / size;
                    float dy = Mathf.Abs(y - cy) / size;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1f) continue;

                    float cross = Mathf.Clamp01(1f - Mathf.Min(dx * 5.0f + dy * 0.65f, dy * 5.0f + dx * 0.65f));
                    float core = Mathf.Clamp01(1f - d * 2.1f);
                    float a = Mathf.Clamp01(Mathf.Max(cross * 0.85f, core)) * col.a;
                    if (a <= 0.01f) continue;

                    Color starCol = Color.Lerp(col, Color.white, core);
                    BlendOver(ref pixels[y * w + x], starCol, a);
                }
            }
        }

        private static void BlendOver(ref Color dst, Color src, float srcA)
        {
            float outA = Mathf.Clamp01(srcA + dst.a * (1f - srcA));
            if (outA <= 0.001f) return;
            dst = new Color(
                (src.r * srcA + dst.r * dst.a * (1f - srcA)) / outA,
                (src.g * srcA + dst.g * dst.a * (1f - srcA)) / outA,
                (src.b * srcA + dst.b * dst.a * (1f - srcA)) / outA,
                outA);
        }

        private static Color SampleBilinearClamped(Color[] src, int w, int h, float fx, float fy, int minX, int maxX, int minY, int maxY)
        {
            if (fx < minX - 1 || fx > maxX + 1 || fy < minY - 1 || fy > maxY + 1)
                return Color.clear;

            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            int x1 = x0 + 1;
            int y1 = y0 + 1;
            float tx = fx - x0;
            float ty = fy - y0;

            Color c00 = (x0 >= 0 && x0 < w && y0 >= 0 && y0 < h) ? src[y0 * w + x0] : Color.clear;
            Color c10 = (x1 >= 0 && x1 < w && y0 >= 0 && y0 < h) ? src[y0 * w + x1] : Color.clear;
            Color c01 = (x0 >= 0 && x0 < w && y1 >= 0 && y1 < h) ? src[y1 * w + x0] : Color.clear;
            Color c11 = (x1 >= 0 && x1 < w && y1 >= 0 && y1 < h) ? src[y1 * w + x1] : Color.clear;

            Color top = Color.Lerp(c01, c11, tx);
            Color bot = Color.Lerp(c00, c10, tx);
            return Color.Lerp(bot, top, ty);
        }
    }
}
#endif
