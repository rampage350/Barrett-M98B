using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace M98B
{
    // Standalone ghillie placement: no WeaponCustomizer needed.
    // Whenever the weapon model builds the mod_ghillie / mod_ghillie_scope slot, the slot bone gets a position / rotation offset
    // taken from the F12 menu (BepInEx config). Change a value and the model on screen updates live (also in the modding screen).
    public static class M98BGhillieOffset
    {
        public static readonly Dictionary<string, SlotOffset> Slots = new Dictionary<string, SlotOffset>();

        public class SlotOffset
        {
            public ConfigEntry<float> X, Y, Z, RotX, RotY, RotZ, Scale;
        }

        public static void Init(ConfigFile cfg, BepInEx.Logging.ManualLogSource log)
        {
            foreach (var slot in new[] { "mod_ghillie", "mod_ghillie_scope" })
            {
                var s = new SlotOffset();
                var sec = "Offset " + slot;
                s.X = cfg.Bind(sec, "Position X", 0f, new ConfigDescription("Metres, along the slot bone's local X axis", new AcceptableValueRange<float>(-1f, 1f)));
                s.Y = cfg.Bind(sec, "Position Y", 0f, new ConfigDescription("Metres, local Y", new AcceptableValueRange<float>(-1f, 1f)));
                s.Z = cfg.Bind(sec, "Position Z", 0f, new ConfigDescription("Metres, local Z", new AcceptableValueRange<float>(-1f, 1f)));
                s.RotX = cfg.Bind(sec, "Rotation X", 0f, new ConfigDescription("Degrees", new AcceptableValueRange<float>(-180f, 180f)));
                s.RotY = cfg.Bind(sec, "Rotation Y", 0f, new ConfigDescription("Degrees", new AcceptableValueRange<float>(-180f, 180f)));
                s.RotZ = cfg.Bind(sec, "Rotation Z", 0f, new ConfigDescription("Degrees", new AcceptableValueRange<float>(-180f, 180f)));
                s.Scale = cfg.Bind(sec, "Scale", 1f, new ConfigDescription("Uniform scale multiplier", new AcceptableValueRange<float>(0.5f, 2f)));
                Slots[slot] = s;
            }

            var target = AccessTools.Method(typeof(ContainerCollectionView.SlotView), nameof(ContainerCollectionView.SlotView.InsertItem));
            if (target == null) { log.LogError("ContainerCollectionView.SlotView.InsertItem not found, ghillie offset disabled"); return; }
            new Harmony("com.m98b.ghillieoffset").Patch(target, postfix: new HarmonyMethod(typeof(M98BGhillieOffset), nameof(Postfix)));
            log.LogInfo("M98B ghillie offset patch installed (F12 > Offset mod_ghillie / Offset mod_ghillie_scope)");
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
            catch (Exception e) { UnityEngine.Debug.LogError("[M98B ghillie] " + e); }
        }
    }

    public class GhillieOffsetBehaviour : MonoBehaviour
    {
        private M98BGhillieOffset.SlotOffset offset;
        private Vector3 basePos, baseScale;
        private Quaternion baseRot;
        private bool hasBase;

        public void Init(M98BGhillieOffset.SlotOffset o)
        {
            if (!hasBase)
            {
                basePos = transform.localPosition; baseRot = transform.localRotation; baseScale = transform.localScale; hasBase = true;
            }
            offset = o;
            Apply();
        }

        private void LateUpdate() { Apply(); }

        private void Apply()
        {
            if (offset == null) return;
            transform.localPosition = basePos + new Vector3(offset.X.Value, offset.Y.Value, offset.Z.Value);
            transform.localRotation = baseRot * Quaternion.Euler(offset.RotX.Value, offset.RotY.Value, offset.RotZ.Value);
            transform.localScale = baseScale * offset.Scale.Value;
        }

        private void OnDestroy()
        {
            if (!hasBase) return;
            transform.localPosition = basePos; transform.localRotation = baseRot; transform.localScale = baseScale;
        }

    }
}
