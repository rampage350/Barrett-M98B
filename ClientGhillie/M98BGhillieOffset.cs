using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace M98B
{
    // Standalone ghillie placement: no WeaponCustomizer needed.
    // Whenever the weapon model builds the mod_ghillie / mod_ghillie_scope slot, the slot bone gets a position / rotation offset
    // set in the F12 menu (BepInEx ConfigurationManager). Change a value and the model on screen updates live.
    public static class M98BGhillieOffset
    {
        public static readonly Dictionary<string, SlotOffset> Slots = new Dictionary<string, SlotOffset>();

        // Bumped whenever any ghillie setting changes. The per-bone behaviours only recompute / re-apply when this changes,
        // instead of rebuilding the transform from the config every frame.
        public static int Version;

        // Performance options (config file only, hidden in F12). Defaults are the cheap settings.
        public static ConfigEntry<bool> CastShadows, ObjectMotionVectors, NormalMaps;

        public class SlotOffset
        {
            public ConfigEntry<float> X, Y, Z, RotX, RotY, RotZ, Scale;
        }

        // Binds everything to the plugin's own Config, so the pivot sliders are listed in the F12 menu.
        public static void Init(ConfigFile cfg, BepInEx.Logging.ManualLogSource log)
        {
            var slots = new[] { "mod_ghillie", "mod_ghillie_scope" };
            var labels = new[] { "Ghillie", "Scope cover" };
            for (int i = 0; i < slots.Length; i++)
            {
                var s = new SlotOffset();
                var sec = "Offset " + slots[i];
                var cat = labels[i];
                s.X = Bind(cfg, sec, cat, "Position X", 0f, 1f, 0.3f, 0.002f, "0.000", 70, "Metres, along the slot bone's local X axis");
                s.Y = Bind(cfg, sec, cat, "Position Y", 0f, 1f, 0.3f, 0.002f, "0.000", 60, "Metres, local Y");
                s.Z = Bind(cfg, sec, cat, "Position Z", 0f, 1f, 0.3f, 0.002f, "0.000", 50, "Metres, local Z");
                s.RotX = Bind(cfg, sec, cat, "Rotation X", 0f, 180f, 180f, 1f, "0.0", 40, "Degrees");
                s.RotY = Bind(cfg, sec, cat, "Rotation Y", 0f, 180f, 180f, 1f, "0.0", 30, "Degrees");
                s.RotZ = Bind(cfg, sec, cat, "Rotation Z", 0f, 180f, 180f, 1f, "0.0", 20, "Degrees");
                s.Scale = Bind(cfg, sec, cat, "Scale", 1f, 0f, 0f, 0.01f, "0.00", 10, "Uniform scale multiplier");
                Slots[slots[i]] = s;
                BindResetAll(cfg, sec, cat, s);
            }

            CastShadows = Hidden(cfg, "Ghillie casts shadows", false,
                "Off = the ~14k-vertex ghillie mesh is not rendered into the shadow cascades (big FPS saving, ghillie only loses its own shadow). Restart the game after changing.");
            ObjectMotionVectors = Hidden(cfg, "Ghillie object motion vectors", true,
                "Keep this On when TAA / DLSS / FSR is used: with it Off the ghillie smears (blurry) while it moves. Restart the game after changing.");
            NormalMaps = Hidden(cfg, "Ghillie normal maps", false,
                "Off = the ghillie materials are drawn without their normal map (one texture sample less per pixel, slightly flatter cloth). Restart the game after changing.");

            // values dialled in with the on-screen editor: import once, then rename the file so it never overrides F12 again
            var pivots = Path.Combine(BepInEx.Paths.ConfigPath, "M98B.ghillie_pivots.cfg");
            try
            {
                if (File.Exists(pivots))
                {
                    ImportPivots(pivots);
                    cfg.Save();
                    var done = pivots + ".imported";
                    if (File.Exists(done)) File.Delete(done);
                    File.Move(pivots, done);
                }
            }
            catch (Exception) { }

            // any change (F12 sliders, Reset, import) invalidates the cached transform targets
            foreach (var so in Slots.Values)
                foreach (var e in new[] { so.X, so.Y, so.Z, so.RotX, so.RotY, so.RotZ, so.Scale })
                    e.SettingChanged += (a, b) => Version++;

            var target = AccessTools.Method(typeof(ContainerCollectionView.SlotView), nameof(ContainerCollectionView.SlotView.InsertItem));
            if (target == null) { return; }
            new Harmony("com.m98b.ghillieoffset").Patch(target, postfix: new HarmonyMethod(typeof(M98BGhillieOffset), nameof(Postfix)));
        }

        // range = hard limit of the value (0 = the Scale row, 0.5 .. 2), slider = travel of the F12 slider
        private static ConfigEntry<float> Bind(ConfigFile cfg, string section, string category, string key, float def,
            float range, float slider, float step, string format, int order, string description)
        {
            var limits = range > 0f ? new AcceptableValueRange<float>(-range, range) : new AcceptableValueRange<float>(0.5f, 2f);
            float min = slider > 0f ? -slider : 0.5f, max = slider > 0f ? slider : 2f;
            var ui = new ConfigurationManagerAttributes
            {
                Category = category,
                Order = order,
                CustomDrawer = e => DrawRow((ConfigEntry<float>)e, min, max, step, format)
            };
            return cfg.Bind(section, key, def, new ConfigDescription(description, limits, ui));
        }

        // slider  [-] value [+]
        private static void DrawRow(ConfigEntry<float> entry, float min, float max, float step, string format)
        {
            float shown = Mathf.Clamp(entry.Value, min, max);
            float slid = GUILayout.HorizontalSlider(shown, min, max, GUILayout.ExpandWidth(true));
            if (slid != shown) entry.Value = slid;
            if (GUILayout.Button("-", GUILayout.Width(26f))) entry.Value -= step;
            GUILayout.Label(entry.Value.ToString(format), GUILayout.Width(48f));
            if (GUILayout.Button("+", GUILayout.Width(26f))) entry.Value += step;
        }

        // a button row; the bound value itself is unused
        private static void BindResetAll(ConfigFile cfg, string section, string category, SlotOffset s)
        {
            var ui = new ConfigurationManagerAttributes
            {
                Category = category,
                Order = 0,
                HideDefaultButton = true,
                HideSettingName = true,
                CustomDrawer = _ =>
                {
                    if (!GUILayout.Button("Reset " + category, GUILayout.ExpandWidth(true))) return;
                    foreach (var e in new[] { s.X, s.Y, s.Z, s.RotX, s.RotY, s.RotZ, s.Scale }) e.Value = (float)e.DefaultValue;
                }
            };
            cfg.Bind(section, "Reset all", false, new ConfigDescription("Reset every value of this part", null, ui));
        }

        private static ConfigEntry<bool> Hidden(ConfigFile cfg, string key, bool def, string description)
        {
            return cfg.Bind("Performance", key, def,
                new ConfigDescription(description, null, new ConfigurationManagerAttributes { Browsable = false }));
        }

        private static void ImportPivots(string path)
        {
            SlotOffset s = null;
            bool performance = false;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.StartsWith("["))
                {
                    s = null;
                    performance = line == "[Performance]";
                    if (line.StartsWith("[Offset ")) Slots.TryGetValue(line.Substring(8).TrimEnd(']'), out s);
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq < 0 || line.StartsWith("#")) continue;
                var key = line.Substring(0, eq).Trim();
                var text = line.Substring(eq + 1).Trim();

                bool on;
                if (performance && bool.TryParse(text, out on))
                {
                    if (key == CastShadows.Definition.Key) CastShadows.Value = on;
                    else if (key == ObjectMotionVectors.Definition.Key) ObjectMotionVectors.Value = on;
                    else if (key == NormalMaps.Definition.Key) NormalMaps.Value = on;
                    continue;
                }

                float v;
                if (s == null || !float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                switch (key)
                {
                    case "Position X": s.X.Value = v; break;
                    case "Position Y": s.Y.Value = v; break;
                    case "Position Z": s.Z.Value = v; break;
                    case "Rotation X": s.RotX.Value = v; break;
                    case "Rotation Y": s.RotY.Value = v; break;
                    case "Rotation Z": s.RotZ.Value = v; break;
                    case "Scale": s.Scale.Value = v; break;
                }
            }
        }

        public static void Postfix(ContainerCollectionView.SlotView __instance, Item item)
        {
            try
            {
                var bone = __instance.Bone;
                if (bone == null) return;
                var existing = bone.gameObject.GetComponent<GhillieOffsetBehaviour>();

                var slot = item?.Parent?.Container as Slot;
                SlotOffset offset = null;
                if (slot != null && slot.ID != null) Slots.TryGetValue(slot.ID, out offset);

                if (offset == null)
                {
                    // pooled bone that is no longer a ghillie bone: restore it
                    if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
                    return;
                }
                if (existing == null) existing = bone.gameObject.AddComponent<GhillieOffsetBehaviour>();
                existing.Init(offset);
            }
            catch (Exception) { }
        }
    }

    // Reduces the per-pixel / per-frame cost of the ghillie meshes without touching the bundles.
    internal static class GhillieRenderTuning
    {
        private static readonly List<Renderer> buf = new List<Renderer>(4);

        // returns false while the ghillie model is not a child of the bone yet (the caller retries a few times)
        public static bool Apply(Transform root)
        {
            buf.Clear();
            root.GetComponentsInChildren(true, buf);
            if (buf.Count == 0) return false;
            bool shadows = M98BGhillieOffset.CastShadows != null && M98BGhillieOffset.CastShadows.Value;
            bool mv = M98BGhillieOffset.ObjectMotionVectors != null && M98BGhillieOffset.ObjectMotionVectors.Value;
            bool normals = M98BGhillieOffset.NormalMaps != null && M98BGhillieOffset.NormalMaps.Value;
            for (int i = 0; i < buf.Count; i++)
            {
                var r = buf[i];
                if (r == null) continue;
                if (!normals)
                {
                    // shared bundle materials: switching the keyword off once is enough for every user of the material
                    foreach (var mat in r.sharedMaterials)
                        if (mat != null && mat.IsKeywordEnabled("_NORMALMAP")) mat.DisableKeyword("_NORMALMAP");
                }
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.motionVectorGenerationMode = mv ? MotionVectorGenerationMode.Object : MotionVectorGenerationMode.ForceNoMotion;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;   // material is non-metallic, smoothness 0: probes add cost, no visible gain
            }
            buf.Clear();
            return true;
        }
    }

    public class GhillieOffsetBehaviour : MonoBehaviour
    {
        private M98BGhillieOffset.SlotOffset offset;
        private Vector3 basePos, baseScale, tPos, tScale;
        private Quaternion baseRot, tRot;
        private bool hasBase;
        private int appliedVersion = -1;
        private bool renderersDone;
        private int renderTries;

        public void Init(M98BGhillieOffset.SlotOffset o)
        {
            if (!hasBase)
            {
                basePos = transform.localPosition; baseRot = transform.localRotation; baseScale = transform.localScale; hasBase = true;
            }
            offset = o;
            Refresh();
        }

        // recompute the targets from the config and write them once
        private void Refresh()
        {
            if (offset == null) return;
            appliedVersion = M98BGhillieOffset.Version;
            tPos = basePos + new Vector3(offset.X.Value, offset.Y.Value, offset.Z.Value);
            tRot = baseRot * Quaternion.Euler(offset.RotX.Value, offset.RotY.Value, offset.RotZ.Value);
            tScale = baseScale * offset.Scale.Value;
            transform.localPosition = tPos; transform.localRotation = tRot; transform.localScale = tScale;
            renderersDone = false; renderTries = 0;
        }

        // Runs after animation. Only writes the transform when something moved it (the animator / pooling reset), not every frame.
        private void LateUpdate()
        {
            if (offset == null) return;
            if (appliedVersion != M98BGhillieOffset.Version) Refresh();

            var t = transform;
            if (t.localPosition != tPos) t.localPosition = tPos;
            if (t.localRotation != tRot) t.localRotation = tRot;
            if (t.localScale != tScale) t.localScale = tScale;

            // the ghillie prefab may be attached to the bone a few frames after InsertItem: retry briefly, then stop
            if (!renderersDone && renderTries < 40 && (Time.frameCount & 7) == 0)
            {
                renderTries++;
                renderersDone = GhillieRenderTuning.Apply(t);
            }
        }

        private void OnDestroy()
        {
            if (!hasBase) return;
            transform.localPosition = basePos; transform.localRotation = baseRot; transform.localScale = baseScale;
        }

    }
}
