using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace M98B
{
    // Live position / rotation offset for the bipod that sits on the vanilla Magpul M-LOK bipod mount (671126b049e181972e0681fa) while that
    // mount is on the M98B (slot mod_mount_002).
    // Same idea as M98BGhillieOffset: whenever the model builds the "mod_bipod" slot of THAT mount, the slot bone gets an offset
    // read from the F12 menu (BepInEx config), so the bipod can be lined up per bipod model while the modding screen is open.
    // Only the mount on the M98B is touched; the same mount / bipod on any other gun is left alone. All values default to 0 (= no change).
    public static class M98BBipodOffset
    {
        const string MountTpl = "671126b049e181972e0681fa";   // vanilla Magpul M-LOK Bipod Mount
        const string WeaponTpl = "6a2b0e5b7d2f4a9031c8e500"; // M98B
        const string SlotName = "mod_bipod";

        public class Offset { public ConfigEntry<float> X, Y, Z, RotX, RotY, RotZ; }

        // bipod template id -> F12 section name
        static readonly Dictionary<string, string> Bipods = new Dictionary<string, string>
        {
            // the vanilla mount only takes this one
            { "5888961624597754281f93f3", "Harris 1A2-BRM" },
        };
        public static readonly Dictionary<string, Offset> Offsets = new Dictionary<string, Offset>();

        public static void Init(ConfigFile cfg, BepInEx.Logging.ManualLogSource log)
        {
            foreach (var kv in Bipods)
            {
                var o = new Offset();
                var sec = "Bipod on M98B mount: " + kv.Value;
                o.X = cfg.Bind(sec, "Position X", 0f, new ConfigDescription("Metres, local X of the mod_bipod bone", new AcceptableValueRange<float>(-0.5f, 0.5f)));
                o.Y = cfg.Bind(sec, "Position Y", 0f, new ConfigDescription("Metres, local Y", new AcceptableValueRange<float>(-0.5f, 0.5f)));
                o.Z = cfg.Bind(sec, "Position Z", 0f, new ConfigDescription("Metres, local Z", new AcceptableValueRange<float>(-0.5f, 0.5f)));
                o.RotX = cfg.Bind(sec, "Rotation X", 0f, new ConfigDescription("Degrees", new AcceptableValueRange<float>(-180f, 180f)));
                o.RotY = cfg.Bind(sec, "Rotation Y", 0f, new ConfigDescription("Degrees", new AcceptableValueRange<float>(-180f, 180f)));
                o.RotZ = cfg.Bind(sec, "Rotation Z", 0f, new ConfigDescription("Degrees", new AcceptableValueRange<float>(-180f, 180f)));
                Offsets[kv.Key] = o;
            }

            var target = AccessTools.Method(typeof(ContainerCollectionView.SlotView), nameof(ContainerCollectionView.SlotView.InsertItem));
            if (target == null) { log.LogError("ContainerCollectionView.SlotView.InsertItem not found, bipod offset disabled"); return; }
            new Harmony("com.m98b.bipodoffset").Patch(target, postfix: new HarmonyMethod(typeof(M98BBipodOffset), nameof(Postfix)));
            log.LogInfo("M98B bipod offset patch installed (F12 > 'Bipod on M98B mount: ...')");
        }

        public static void Postfix(ContainerCollectionView.SlotView __instance, Item item)
        {
            try
            {
                var bone = __instance.Bone;
                if (bone == null) return;
                var existing = bone.gameObject.GetComponent<BipodOffsetBehaviour>();

                Offset offset = null;
                var slot = item?.Parent?.Container as Slot;
                if (slot != null && slot.ID == SlotName && item != null &&
                    slot.ParentItem != null && slot.ParentItem.TemplateId.ToString() == MountTpl)
                {
                    var gunSlot = slot.ParentItem.Parent?.Container as Slot;   // the weapon slot the mount sits in
                    if (gunSlot != null && gunSlot.ParentItem != null && gunSlot.ParentItem.TemplateId.ToString() == WeaponTpl)
                        Offsets.TryGetValue(item.TemplateId.ToString(), out offset);
                }

                if (offset == null)
                {
                    // pooled bone that no longer carries one of our bipods: restore it
                    if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
                    return;
                }
                if (existing == null) existing = bone.gameObject.AddComponent<BipodOffsetBehaviour>();
                existing.Init(offset);
            }
            catch (Exception e) { UnityEngine.Debug.LogError("[M98B bipod] " + e); }
        }
    }

    public class BipodOffsetBehaviour : MonoBehaviour
    {
        private M98BBipodOffset.Offset offset;
        private Vector3 basePos;
        private Quaternion baseRot;
        private bool hasBase;

        public void Init(M98BBipodOffset.Offset o)
        {
            if (!hasBase) { basePos = transform.localPosition; baseRot = transform.localRotation; hasBase = true; }
            offset = o;
            Apply();
        }

        private void LateUpdate() { Apply(); }

        private void Apply()
        {
            if (offset == null) return;
            transform.localPosition = basePos + new Vector3(offset.X.Value, offset.Y.Value, offset.Z.Value);
            transform.localRotation = baseRot * Quaternion.Euler(offset.RotX.Value, offset.RotY.Value, offset.RotZ.Value);
        }

        private void OnDestroy()
        {
            if (!hasBase) return;
            transform.localPosition = basePos; transform.localRotation = baseRot;
        }
    }
}
