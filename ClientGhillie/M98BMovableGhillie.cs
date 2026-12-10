using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;

// Add this file to the M98B mod's EXISTING client plugin project (same dll as the
// M98B client code / skins plugin). It does not create a new mod.
//
// What it does: WeaponCustomizer only lets you drag attachments whose bone/slot name is in
// its private EditPatches.MovableMods list. mod_ghillie and mod_ghillie_scope are not in that
// list, so their white dot never becomes draggable. This appends them at startup.
//
// If you already have a [BepInPlugin] class, don't add a second one: call
// M98BMovableGhillie.Apply(Logger) from its Start() method instead.
namespace M98B
{
    [BepInDependency("com.tyfon.weaponcustomizer", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInPlugin("com.m98b.movableghillie", "M98B Movable Ghillie", "1.0.0")]
    public class M98BMovableGhillie : BaseUnityPlugin
    {
        // Must match the transform (bone) names in the M98B prefab, which are the slot names.
        private static readonly string[] Extra =
        {
            "mod_ghillie",
            "mod_ghillie_scope"
        };

        // Start() runs after every plugin's Awake(), so WeaponCustomizer is already loaded
        // without needing a BepInDependency.
        private void Awake()
        {
            // standalone placement (F12 offsets): works without WeaponCustomizer
            M98BGhillieOffset.Init(Config, Logger);
            // bipod placement on the M98B bipod mount (F12 offsets)
            M98BBipodOffset.Init(Config, Logger);
        }

        private void Start()
        {
            Apply(Logger);
        }

        public static void Apply(ManualLogSource log)
        {
            try
            {
                // find WeaponCustomizer by its BepInEx GUID first, then by assembly name
                var wcAsm = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("com.tyfon.weaponcustomizer", out var info)
                    ? info.Instance.GetType().Assembly
                    : AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name.IndexOf("WeaponCustomizer", StringComparison.OrdinalIgnoreCase) >= 0);
                if (wcAsm == null)
                {
                    log.LogWarning("WeaponCustomizer not installed: ghillie is placed with the F12 offsets only (no dragging)");
                    return;
                }

                var type = wcAsm.GetType("WeaponCustomizer.EditPatches", true);
                var field = type.GetField("MovableMods", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null)
                {
                    log.LogWarning("WeaponCustomizer.EditPatches.MovableMods not found (version changed?)");
                    return;
                }

                var current = (string[])field.GetValue(null);
                var merged = current.Union(Extra).ToArray();
                field.SetValue(null, merged); // works on Mono even though the field is readonly
                log.LogInfo("Added to WeaponCustomizer movable list: " + string.Join(", ", Extra));
            }
            catch (Exception e)
            {
                log.LogError("Failed to patch WeaponCustomizer movable list: " + e);
            }
        }
    }
}
