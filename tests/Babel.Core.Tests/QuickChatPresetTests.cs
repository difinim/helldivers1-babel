using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Babel.Core.Models;
using Babel.Core.Services;
using Babel.Core.Utilities;
using Xunit;

namespace Babel.Core.Tests;

public class QuickChatPresetTests
{
    [Fact]
    public void QuickChatPreset_DefaultCreation_HasDefaultNameAndLayers()
    {
        var preset = new QuickChatPreset();

        Assert.Equal("default", preset.Name);
        Assert.NotNull(preset.Id);
        Assert.NotEmpty(preset.Id);
        Assert.NotNull(preset.Layers);
    }

    [Fact]
    public void QuickChatPreset_CustomNameAndLayers_InitializesProperly()
    {
        var customLayers = new List<QuickChatLayer>
        {
            QuickChatLayer.CreateRootLayer(),
            new QuickChatLayer("Combat", "#50A0FF")
        };

        var preset = new QuickChatPreset("Tactical Callouts", customLayers);

        Assert.Equal("Tactical Callouts", preset.Name);
        Assert.Equal(2, preset.Layers.Count);
        Assert.Equal("Combat", preset.Layers[1].Name);
    }

    [Fact]
    public void QuickChatPreset_PropertyChanged_FiresWhenNameChanges()
    {
        var preset = new QuickChatPreset("Initial");
        var changedProperties = new List<string>();
        preset.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName != null) changedProperties.Add(e.PropertyName);
        };

        preset.Name = "Renamed";

        Assert.Contains(nameof(QuickChatPreset.Name), changedProperties);
        Assert.Equal("Renamed", preset.Name);
    }

    [Fact]
    public void BabelConfig_DefaultState_ContainsEmbeddedPresetsWithDefaultRS()
    {
        var config = new BabelConfig();

        Assert.NotNull(config.QuickChatPresets);
        Assert.Equal(3, config.QuickChatPresets.Count);

        var names = config.QuickChatPresets.Select(p => p.Name).ToList();
        Assert.Contains("Shortest path", names);
        Assert.Contains("Logical path", names);
        Assert.Contains("RS", names);

        var defaultPreset = config.GetDefaultPreset();
        Assert.Equal("RS", defaultPreset.Name);
        Assert.True(defaultPreset.IsDefault);
        Assert.NotEmpty(defaultPreset.Layers);
        Assert.True(defaultPreset.Layers[0].IsRoot);
    }

    [Fact]
    public void BabelConfig_GetSelectedPreset_ReturnsDefaultWhenNoSelectionOrEmpty()
    {
        var config = new BabelConfig();
        var selected = config.GetSelectedPreset();

        Assert.NotNull(selected);
        Assert.Equal("RS", selected.Name);
        Assert.Equal(selected.Id, config.SelectedPresetId);
    }

    [Fact]
    public void BabelConfig_GetSelectedPreset_ReturnsMatchingPresetWhenIdSet()
    {
        var config = new BabelConfig();
        var secondPreset = new QuickChatPreset("Secondary", BabelConfig.CreateDefaultLayers());
        config.QuickChatPresets.Add(secondPreset);
        config.SelectedPresetId = secondPreset.Id;

        var selected = config.GetSelectedPreset();

        Assert.Same(secondPreset, selected);
        Assert.Equal("Secondary", selected.Name);
    }

    [Fact]
    public void BabelConfig_QuickChatLayers_ReflectsCurrentlySelectedPreset()
    {
        var config = new BabelConfig();
        var defaultPreset = config.GetSelectedPreset();
        int defaultPresetLayerCount = defaultPreset.Layers.Count;

        var customLayer = new QuickChatLayer("CustomLayer", "#50A0FF");
        var secondPreset = new QuickChatPreset("SecondPreset", new List<QuickChatLayer>
        {
            QuickChatLayer.CreateRootLayer(),
            customLayer
        });
        config.QuickChatPresets.Add(secondPreset);

        // Initially on default preset
        Assert.Equal(defaultPresetLayerCount, config.QuickChatLayers.Count);

        // Switch to second preset
        config.SelectedPresetId = secondPreset.Id;
        Assert.Equal(2, config.QuickChatLayers.Count);
        Assert.Equal("CustomLayer", config.QuickChatLayers[1].Name);

        // Modify through QuickChatLayers property
        config.QuickChatLayers.Add(new QuickChatLayer("ThirdLayer", "#B450FF"));
        Assert.Equal(3, secondPreset.Layers.Count);
        Assert.Equal(defaultPresetLayerCount, defaultPreset.Layers.Count); // Default preset remains untouched
    }

    [Fact]
    public void ConfigurationService_ValidateAndNormalize_EnsuresDefaultPresetsRestoredWhenEmpty()
    {
        var config = new BabelConfig
        {
            QuickChatPresets = new List<QuickChatPreset>()
        };

        ConfigurationService.ValidateAndNormalize(config);

        Assert.Equal(3, config.QuickChatPresets.Count);
        Assert.Equal("RS", config.GetDefaultPreset().Name);
        Assert.Equal(config.GetDefaultPreset().Id, config.SelectedPresetId);
    }

    [Fact]
    public void ConfigurationService_ValidateAndNormalize_EnsuresPresetLayersAndSlicesValid()
    {
        var preset = new QuickChatPreset("TestPreset", new List<QuickChatLayer>
        {
            new QuickChatLayer("NormalLayer", "#FFC800", isRoot: false)
        });
        // Clear slices to test repair
        preset.Layers[0].Slices.Clear();

        var config = new BabelConfig
        {
            QuickChatPresets = new List<QuickChatPreset> { preset }
        };

        ConfigurationService.ValidateAndNormalize(config);

        // Root layer should have been inserted
        Assert.Equal(2, preset.Layers.Count);
        Assert.True(preset.Layers[0].IsRoot);

        // Slices should have been restored to 8
        Assert.Equal(8, preset.Layers[1].Slices.Count);
    }

    [Fact]
    public void ConfigurationService_SaveAndLoad_RoundTripsMultiplePresets()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"babel_test_presets_{Guid.NewGuid():N}.json");
        try
        {
            var service = new ConfigurationService(tempFile);
            var original = new BabelConfig();

            var combatPreset = new QuickChatPreset("Combat", new List<QuickChatLayer>
            {
                QuickChatLayer.CreateRootLayer(),
                new QuickChatLayer("Offense", "#FFC800")
            });
            original.QuickChatPresets.Add(combatPreset);
            original.SelectedPresetId = combatPreset.Id;

            service.Save(original);
            Assert.True(File.Exists(tempFile));

            var loaded = service.Load();
            Assert.Equal(4, loaded.QuickChatPresets.Count);
            Assert.Contains(loaded.QuickChatPresets, p => p.Name == "Combat");
            Assert.Equal(combatPreset.Id, loaded.SelectedPresetId);
            Assert.Equal("Combat", loaded.GetSelectedPreset().Name);
            Assert.Equal(2, loaded.QuickChatLayers.Count);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void PresetManagement_ImportExportLayers_AffectsOnlyCurrentSelectedPreset()
    {
        var config = new BabelConfig();
        var preset1 = config.GetSelectedPreset(); // "default"

        var preset2 = new QuickChatPreset("Preset2", BabelConfig.CreateDefaultLayers());
        config.QuickChatPresets.Add(preset2);

        // Active is preset1
        config.SelectedPresetId = preset1.Id;

        // Create export json with 2 layers
        var exportedLayers = new List<QuickChatLayer>
        {
            QuickChatLayer.CreateRootLayer(),
            new QuickChatLayer("ExportedLayer", "#50FFDC")
        };
        string json = QuickChatJsonHelper.ExportLayers(exportedLayers);

        // Parse and import into active preset
        var parsed = QuickChatJsonHelper.ParseLayers(json);
        config.QuickChatLayers = parsed;

        // Verify preset1 has the imported layers
        Assert.Equal(2, preset1.Layers.Count);
        Assert.Equal("ExportedLayer", preset1.Layers[1].Name);

        // Verify preset2 was unaffected
        Assert.Single(preset2.Layers);
    }

    [Fact]
    public void QuickChatPreset_CloneLayers_DeepCopiesAndRemapsLayerLinks()
    {
        var root = QuickChatLayer.CreateRootLayer();
        var subLayer = new QuickChatLayer("SubLayer", "#B450FF");

        // Link root slice to subLayer
        var northSlice = root.GetSlice(RadialSliceDirection.North);
        northSlice.SetLayer(subLayer.Id, subLayer.Name, subLayer.Color);

        // Put a message slice on subLayer
        var eastSlice = subLayer.GetSlice(RadialSliceDirection.East);
        eastSlice.SetMessage("Calling in Hellbomb!", "Hellbomb");

        var originLayers = new List<QuickChatLayer> { root, subLayer };

        var cloned = QuickChatPreset.CloneLayers(originLayers);

        Assert.Equal(2, cloned.Count);

        var clonedRoot = cloned[0];
        var clonedSub = cloned[1];

        // Ensure new distinct IDs were generated
        Assert.NotEqual(root.Id, clonedRoot.Id);
        Assert.NotEqual(subLayer.Id, clonedSub.Id);

        // Ensure layer properties were preserved
        Assert.True(clonedRoot.IsRoot);
        Assert.Equal("SubLayer", clonedSub.Name);
        Assert.Equal("#B450FF", clonedSub.Color);

        // Ensure root slice points to the NEW cloned sublayer ID, not the old one
        var clonedNorthSlice = clonedRoot.GetSlice(RadialSliceDirection.North);
        Assert.Equal(RadialSlotType.Layer, clonedNorthSlice.SlotType);
        Assert.Equal(clonedSub.Id, clonedNorthSlice.TargetLayerId);
        Assert.Equal("SubLayer", clonedNorthSlice.TargetLayerName);
        Assert.Equal("#B450FF", clonedNorthSlice.TargetLayerColor);

        // Ensure message on sublayer is preserved
        var clonedEastSlice = clonedSub.GetSlice(RadialSliceDirection.East);
        Assert.Equal(RadialSlotType.Message, clonedEastSlice.SlotType);
        Assert.Equal("Calling in Hellbomb!", clonedEastSlice.MessageText);
        Assert.Equal("Hellbomb", clonedEastSlice.SliceName);
        Assert.Equal("NumPad6", clonedEastSlice.Shortcut);
    }

    [Fact]
    public void QuickChatPreset_CloneLayers_NullOrEmpty_ReturnsDefaultLayers()
    {
        var resultNull = QuickChatPreset.CloneLayers(null!);
        Assert.Single(resultNull);
        Assert.True(resultNull[0].IsRoot);

        var resultEmpty = QuickChatPreset.CloneLayers(new List<QuickChatLayer>());
        Assert.Single(resultEmpty);
        Assert.True(resultEmpty[0].IsRoot);
    }

    [Fact]
    public void QuickChatPreset_CloneLayers_DeeplyNestedHierarchy_PreservesAllLevelsAndRemapsTargets()
    {
        // Construct a deeply nested layer chain beyond the former 3-level limit:
        // Root (depth 1) -> L2 (depth 2) -> L3 (depth 3) -> L4 (depth 4) -> L5 (depth 5) -> L6 (depth 6)
        var root = QuickChatLayer.CreateRootLayer();
        var l2 = new QuickChatLayer("Layer 2", "#50A0FF");
        var l3 = new QuickChatLayer("Layer 3", "#B450FF");
        var l4 = new QuickChatLayer("Layer 4", "#50FFDC");
        var l5 = new QuickChatLayer("Layer 5", "#FFA000");
        var l6 = new QuickChatLayer("Layer 6", "#FF4081");

        root.GetSlice(RadialSliceDirection.North).SetLayer(l2.Id, l2.Name, l2.Color);
        l2.GetSlice(RadialSliceDirection.North).SetLayer(l3.Id, l3.Name, l3.Color);
        l3.GetSlice(RadialSliceDirection.North).SetLayer(l4.Id, l4.Name, l4.Color);
        l4.GetSlice(RadialSliceDirection.North).SetLayer(l5.Id, l5.Name, l5.Color);
        l5.GetSlice(RadialSliceDirection.North).SetLayer(l6.Id, l6.Name, l6.Color);
        l6.GetSlice(RadialSliceDirection.East).SetMessage("Deep message", "Deep");

        var allLayers = new List<QuickChatLayer> { root, l2, l3, l4, l5, l6 };
        var cloned = QuickChatPreset.CloneLayers(allLayers);

        Assert.Equal(6, cloned.Count);

        for (int i = 0; i < 5; i++)
        {
            var parent = cloned[i];
            var child = cloned[i + 1];

            // Verify parent north slice points to cloned child
            var northSlice = parent.GetSlice(RadialSliceDirection.North);
            Assert.Equal(RadialSlotType.Layer, northSlice.SlotType);
            Assert.Equal(child.Id, northSlice.TargetLayerId);
            Assert.Equal(child.Name, northSlice.TargetLayerName);
            Assert.NotEqual(allLayers[i + 1].Id, child.Id);
        }

        // Verify deepest leaf layer has the message preserved
        var leaf = cloned[5];
        var eastSlice = leaf.GetSlice(RadialSliceDirection.East);
        Assert.Equal(RadialSlotType.Message, eastSlice.SlotType);
        Assert.Equal("Deep message", eastSlice.MessageText);
        Assert.Equal("Deep", eastSlice.SliceName);
    }

    [Fact]
    public void BabelConfig_GetActiveDialerPreset_DecoupledFromSelectedPreset()
    {
        var config = new BabelConfig();
        var preset1 = config.GetSelectedPreset(); // "default"

        var preset2 = new QuickChatPreset("Combat", BabelConfig.CreateDefaultLayers());
        config.QuickChatPresets.Add(preset2);

        // Editor is on preset1, but real dialer overlay is on preset2
        config.SelectedPresetId = preset1.Id;
        config.ActiveDialerPresetId = preset2.Id;

        Assert.Equal(preset1.Id, config.GetSelectedPreset().Id);
        Assert.Equal(preset2.Id, config.GetActiveDialerPreset().Id);
        Assert.NotEqual(config.GetSelectedPreset().Id, config.GetActiveDialerPreset().Id);
    }

    [Fact]
    public void BabelConfig_CyclicDialerPresetSwitching_TraversesAllPresetsCircularity()
    {
        var config = new BabelConfig();
        var p1 = new QuickChatPreset("P1", BabelConfig.CreateDefaultLayers());
        var p2 = new QuickChatPreset("Combat", BabelConfig.CreateDefaultLayers());
        var p3 = new QuickChatPreset("Emotes", BabelConfig.CreateDefaultLayers());
        config.QuickChatPresets = new List<QuickChatPreset> { p1, p2, p3 };

        // Keep editor on p1
        config.SelectedPresetId = p1.Id;

        // Start overlay on p1
        config.ActiveDialerPresetId = p1.Id;

        // Cycle 1 -> p2
        var presets = config.QuickChatPresets;
        int idx1 = presets.FindIndex(p => p.Id == config.GetActiveDialerPreset().Id);
        config.ActiveDialerPresetId = presets[(idx1 + 1) % presets.Count].Id;
        Assert.Equal(p2.Id, config.GetActiveDialerPreset().Id);
        Assert.Equal(p1.Id, config.SelectedPresetId); // Editor untouched

        // Cycle 2 -> p3
        int idx2 = presets.FindIndex(p => p.Id == config.GetActiveDialerPreset().Id);
        config.ActiveDialerPresetId = presets[(idx2 + 1) % presets.Count].Id;
        Assert.Equal(p3.Id, config.GetActiveDialerPreset().Id);
        Assert.Equal(p1.Id, config.SelectedPresetId); // Editor untouched

        // Cycle 3 -> back to p1
        int idx3 = presets.FindIndex(p => p.Id == config.GetActiveDialerPreset().Id);
        config.ActiveDialerPresetId = presets[(idx3 + 1) % presets.Count].Id;
        Assert.Equal(p1.Id, config.GetActiveDialerPreset().Id);
        Assert.Equal(p1.Id, config.SelectedPresetId); // Editor untouched
    }

    [Fact]
    public void ConfigurationService_ValidateAndNormalize_PreservesOrRestoresActiveDialerPresetId()
    {
        var config = new BabelConfig
        {
            QuickChatPresets = new List<QuickChatPreset>
            {
                new QuickChatPreset("P1", BabelConfig.CreateDefaultLayers()),
                new QuickChatPreset("P2", BabelConfig.CreateDefaultLayers())
            },
            SelectedPresetId = "",
            ActiveDialerPresetId = "non-existent-id"
        };

        ConfigurationService.ValidateAndNormalize(config);

        Assert.Equal(config.QuickChatPresets[0].Id, config.SelectedPresetId);
        Assert.Equal(config.SelectedPresetId, config.ActiveDialerPresetId);

        // Now set valid ActiveDialerPresetId and verify preserved
        config.ActiveDialerPresetId = config.QuickChatPresets[1].Id;
        ConfigurationService.ValidateAndNormalize(config);
        Assert.Equal(config.QuickChatPresets[1].Id, config.ActiveDialerPresetId);
    }

    [Fact]
    public void BabelConfig_GetDefaultPreset_ReturnsDefaultPresetAndSyncsFlags()
    {
        var config = new BabelConfig();
        var p1 = config.GetDefaultPreset();
        Assert.True(p1.IsDefault);
        Assert.Equal(p1.Id, config.DefaultPresetId);

        var p2 = new QuickChatPreset("Tactical", BabelConfig.CreateDefaultLayers());
        config.QuickChatPresets.Add(p2);

        // Make p2 the default
        config.DefaultPresetId = p2.Id;
        var resolved = config.GetDefaultPreset();

        Assert.Equal(p2.Id, resolved.Id);
        Assert.True(p2.IsDefault);
        Assert.False(p1.IsDefault);
    }

    [Fact]
    public void ConfigurationService_ValidateAndNormalize_PreservesAndSyncsDefaultPresetId()
    {
        var p1 = new QuickChatPreset("P1", BabelConfig.CreateDefaultLayers());
        var p2 = new QuickChatPreset("P2", BabelConfig.CreateDefaultLayers());

        var config = new BabelConfig
        {
            QuickChatPresets = new List<QuickChatPreset> { p1, p2 },
            DefaultPresetId = ""
        };

        ConfigurationService.ValidateAndNormalize(config);

        Assert.Equal(p1.Id, config.DefaultPresetId);
        Assert.True(p1.IsDefault);
        Assert.False(p2.IsDefault);

        // Set p2 as default
        config.DefaultPresetId = p2.Id;
        ConfigurationService.ValidateAndNormalize(config);

        Assert.Equal(p2.Id, config.DefaultPresetId);
        Assert.True(p2.IsDefault);
        Assert.False(p1.IsDefault);
    }

    [Fact]
    public void BabelConfig_CreateDefaultPresets_Loads3EmbeddedPresetsWithRSDefault()
    {
        var presets1 = BabelConfig.CreateDefaultPresets();
        var presets2 = BabelConfig.CreateDefaultPresets();

        Assert.Equal(3, presets1.Count);
        Assert.Equal(3, presets2.Count);

        var names = presets1.Select(p => p.Name).ToList();
        Assert.Contains("Shortest path", names);
        Assert.Contains("Logical path", names);
        Assert.Contains("RS", names);

        var shortestPath = presets1.First(p => p.Name == "Shortest path");
        Assert.False(shortestPath.IsDefault);
        Assert.Equal(13, shortestPath.Layers.Count);

        var logicalPath = presets1.First(p => p.Name == "Logical path");
        Assert.False(logicalPath.IsDefault);
        Assert.Equal(17, logicalPath.Layers.Count);

        var rs = presets1.First(p => p.Name == "RS");
        Assert.True(rs.IsDefault);
        Assert.Equal(14, rs.Layers.Count);

        // Verify all embedded presets have valid root layers, 8 slices per layer, and valid layer links
        foreach (var preset in presets1)
        {
            Assert.NotEmpty(preset.Layers);
            Assert.True(preset.Layers[0].IsRoot);
            var layerIds = preset.Layers.Select(l => l.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var layer in preset.Layers)
            {
                Assert.Equal(8, layer.Slices.Count);
                foreach (var slice in layer.Slices)
                {
                    if (slice.SlotType == RadialSlotType.Layer)
                    {
                        Assert.False(string.IsNullOrWhiteSpace(slice.TargetLayerId));
                        Assert.Contains(slice.TargetLayerId, layerIds);
                    }
                }
            }
        }

        // Verify independent instances
        presets1.Clear();
        Assert.Equal(3, presets2.Count);
    }

    [Fact]
    public void ConfigurationService_UpdateDoesNotOverwriteCustomUserPresets()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"babel_test_custom_user_{Guid.NewGuid():N}.json");
        try
        {
            var service = new ConfigurationService(tempFile);

            // User has their own custom preset setup
            var customConfig = new BabelConfig();
            var myCustomPreset = new QuickChatPreset("My Custom Squad", new List<QuickChatLayer>
            {
                QuickChatLayer.CreateRootLayer(),
                new QuickChatLayer("Tactics", "#FF5050")
            });
            var mySlice = myCustomPreset.Layers[1].GetSlice(RadialSliceDirection.North);
            mySlice.SetMessage("Cover me while I reload!", "Cover");

            customConfig.QuickChatPresets = new List<QuickChatPreset> { myCustomPreset };
            customConfig.DefaultPresetId = myCustomPreset.Id;
            customConfig.SelectedPresetId = myCustomPreset.Id;
            customConfig.ActiveDialerPresetId = myCustomPreset.Id;

            service.Save(customConfig);

            // Simulate application update restart: Load config from disk with new app code
            var loadedConfig = service.Load();

            // Custom setup must NOT have been overwritten with default presets (Shortest path, Logical path, RS)
            Assert.Single(loadedConfig.QuickChatPresets);
            Assert.Equal("My Custom Squad", loadedConfig.QuickChatPresets[0].Name);
            Assert.Equal(myCustomPreset.Id, loadedConfig.QuickChatPresets[0].Id);
            Assert.Equal(myCustomPreset.Id, loadedConfig.DefaultPresetId);
            Assert.Equal(myCustomPreset.Id, loadedConfig.SelectedPresetId);
            Assert.Equal(myCustomPreset.Id, loadedConfig.ActiveDialerPresetId);

            var tacticLayer = loadedConfig.QuickChatPresets[0].Layers.FirstOrDefault(l => l.Name == "Tactics");
            Assert.NotNull(tacticLayer);
            var northSlice = tacticLayer.GetSlice(RadialSliceDirection.North);
            Assert.Equal("Cover me while I reload!", northSlice.MessageText);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
