using System;
using BepInEx.Configuration;

// Read by BepInEx ConfigurationManager (the F12 menu) through reflection: the class and field names must stay exactly like this.
#pragma warning disable 0649
internal sealed class ConfigurationManagerAttributes
{
    public string Category;
    public int? Order;
    public bool? Browsable;
    public bool? HideDefaultButton;
    public bool? HideSettingName;
    public Action<ConfigEntryBase> CustomDrawer;
}
