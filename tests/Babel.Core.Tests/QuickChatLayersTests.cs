using System;
using System.Collections.Generic;
using System.Text.Json;
using Babel.Core.Models;
using Babel.Core.Utilities;
using Xunit;

namespace Babel.Core.Tests;

public class QuickChatLayersTests
{
    [Fact]
    public void QuickChatLayer_DefaultCreation_Has8SlicesAndGoldColor()
    {
        var layer = QuickChatLayer.CreateDefaultLayer(1);

        Assert.Equal("Layer 1", layer.Name);
        Assert.Equal("#FFC800", layer.Color);
        Assert.False(layer.IsRoot);
        Assert.Equal(8, layer.Slices.Count);

        var north = layer.GetSlice(RadialSliceDirection.North);
        Assert.Equal("Moving to objective!", north.MessageText);
        Assert.Equal("Objective", north.SliceName);
        Assert.Equal("Objective", north.DisplayName);
        Assert.Equal("NumPad8", north.Shortcut);
        Assert.Equal(RadialSlotType.Message, north.SlotType);
    }

    [Fact]
    public void QuickChatLayer_CreateRootLayer_Has8EmptySlicesAndIsRootTrue()
    {
        var root = QuickChatLayer.CreateRootLayer();

        Assert.Equal("Root layer", root.Name);
        Assert.True(root.IsRoot);
        Assert.Equal(8, root.Slices.Count);

        foreach (var slice in root.Slices)
        {
            Assert.Equal(RadialSlotType.Empty, slice.SlotType);
            Assert.Empty(slice.DisplayName);
            Assert.Empty(slice.MessageText);
            Assert.Null(slice.TargetLayerId);
        }
    }

    [Fact]
    public void QuickChatLayer_RootLayer_NameIsImmutable()
    {
        var root = QuickChatLayer.CreateRootLayer();
        Assert.Equal(QuickChatLayer.RootLayerName, root.Name);

        root.Name = "Custom Name";
        Assert.Equal(QuickChatLayer.RootLayerName, root.Name);

        var normal = new QuickChatLayer("Custom Name", "#50A0FF", isRoot: false);
        Assert.Equal("Custom Name", normal.Name);

        normal.IsRoot = true;
        Assert.Equal(QuickChatLayer.RootLayerName, normal.Name);
    }

    [Fact]
    public void QuickChatLayer_IndependentLayer_ExistsWithoutSlotBinding()
    {
        var independent = new QuickChatLayer("Support", "#50FFDC");
        Assert.Equal("Support", independent.Name);
        Assert.Equal("#50FFDC", independent.Color);
        Assert.False(independent.IsRoot);
        Assert.Equal(8, independent.Slices.Count);

        // All slices start empty unless explicitly bound
        Assert.All(independent.Slices, s => Assert.Equal(RadialSlotType.Empty, s.SlotType));
    }

    [Fact]
    public void QuickChatLayer_PaletteColors_CycleThroughPlayerColors()
    {
        Assert.Equal("#FFC800", QuickChatLayer.GetPaletteColorForIndex(1)); // P1 Gold
        Assert.Equal("#50A0FF", QuickChatLayer.GetPaletteColorForIndex(2)); // P2 Blue
        Assert.Equal("#B450FF", QuickChatLayer.GetPaletteColorForIndex(3)); // P3 Purple
        Assert.Equal("#50FFDC", QuickChatLayer.GetPaletteColorForIndex(4)); // P4 Cyan
        Assert.Equal("#FFC800", QuickChatLayer.GetPaletteColorForIndex(5)); // Cycle
    }

    [Fact]
    public void QuickChatLayer_GetRandomPaletteColor_ReturnsValidPaletteColor()
    {
        for (int i = 0; i < 20; i++)
        {
            var color = QuickChatLayer.GetRandomPaletteColor("#FFC800");
            Assert.Contains(color, QuickChatLayer.PlayerColorPalette);
            Assert.NotEqual("#FFC800", color);
        }
    }

    [Fact]
    public void RadialSlice_DisplayName_FallsBackToTruncatedMessageWhenSliceNameIsEmpty()
    {
        var slice = new RadialSlice(RadialSliceDirection.East, "", "Clear the area / Incoming stratagem!");
        Assert.Equal("Clear the area / ...", slice.DisplayName);

        var shortSlice = new RadialSlice(RadialSliceDirection.West, "", "Fall back!");
        Assert.Equal("Fall back!", shortSlice.DisplayName);

        var namedSlice = new RadialSlice(RadialSliceDirection.West, "Retreat", "Fall back!");
        Assert.Equal("Retreat", namedSlice.DisplayName);
    }

    [Fact]
    public void RadialSlice_LayerSlot_DisplaysPlusIndicatorAndTargetName()
    {
        var slice = new RadialSlice(RadialSliceDirection.North);
        slice.SetLayer("layer-123", "Commands", "#50A0FF");

        Assert.Equal(RadialSlotType.Layer, slice.SlotType);
        Assert.Equal("layer-123", slice.TargetLayerId);
        Assert.Equal("Commands", slice.TargetLayerName);
        Assert.Equal("#50A0FF", slice.TargetLayerColor);
        Assert.Equal("[+] Commands", slice.DisplayName);
    }

    [Fact]
    public void RadialSlice_Clear_ResetsToEmpty()
    {
        var slice = new RadialSlice(RadialSliceDirection.North);
        slice.SetLayer("layer-123", "Commands");
        Assert.Equal(RadialSlotType.Layer, slice.SlotType);

        slice.Clear();
        Assert.Equal(RadialSlotType.Empty, slice.SlotType);
        Assert.Null(slice.TargetLayerId);
        Assert.Null(slice.TargetLayerName);
        Assert.Empty(slice.DisplayName);
        Assert.Empty(slice.MessageText);
    }

    [Fact]
    public void BabelConfig_EnsureRootLayerMigrated_BindsExistingLayersToRootSlots()
    {
        var layers = new List<QuickChatLayer>
        {
            QuickChatLayer.CreateDefaultLayer(1, "Tactical", "#FFC800"),
            QuickChatLayer.CreateDefaultLayer(2, "Emojis", "#50A0FF")
        };

        var root = BabelConfig.EnsureRootLayerMigrated(layers);

        Assert.NotNull(root);
        Assert.True(root.IsRoot);
        Assert.Equal(3, layers.Count);
        Assert.Same(root, layers[0]);

        var slot0 = root.GetSlice(RadialSliceDirection.North);
        Assert.Equal(RadialSlotType.Layer, slot0.SlotType);
        Assert.Equal(layers[1].Id, slot0.TargetLayerId);
        Assert.Equal("Tactical", slot0.TargetLayerName);

        var slot1 = root.GetSlice(RadialSliceDirection.NorthEast);
        Assert.Equal(RadialSlotType.Layer, slot1.SlotType);
        Assert.Equal(layers[2].Id, slot1.TargetLayerId);
        Assert.Equal("Emojis", slot1.TargetLayerName);
    }

    [Fact]
    public void ExportAndParseLayers_WithRoot_PreservesHierarchy()
    {
        var root = QuickChatLayer.CreateRootLayer();
        var cat = QuickChatLayer.CreateDefaultLayer(2, "Commands", "#50A0FF");
        root.GetSlice(RadialSliceDirection.North).SetLayer(cat.Id, cat.Name, cat.Color);

        var layers = new List<QuickChatLayer> { root, cat };

        string json = QuickChatJsonHelper.ExportLayers(layers);
        Assert.NotNull(json);

        var parsed = QuickChatJsonHelper.ParseLayers(json);
        Assert.Equal(2, parsed.Count);
        Assert.True(parsed[0].IsRoot);
        Assert.Equal("Root layer", parsed[0].Name);
        Assert.Equal(RadialSlotType.Layer, parsed[0].GetSlice(RadialSliceDirection.North).SlotType);
        Assert.Equal("[+] Commands", parsed[0].GetSlice(RadialSliceDirection.North).DisplayName);

        Assert.False(parsed[1].IsRoot);
        Assert.Equal("Commands", parsed[1].Name);
    }

    [Fact]
    public void ParseLayers_FromLegacyFlatLayers_AutomaticallyMigratesWithRootBinding()
    {
        var layers = new List<QuickChatLayer>
        {
            QuickChatLayer.CreateDefaultLayer(1, "Tactical", "#FFC800"),
            QuickChatLayer.CreateDefaultLayer(2, "Casual", "#50A0FF")
        };

        string json = QuickChatJsonHelper.ExportLayers(layers);
        var parsed = QuickChatJsonHelper.ParseLayers(json);

        // Migrated with Root prepended and bound
        Assert.Equal(3, parsed.Count);
        Assert.True(parsed[0].IsRoot);
        Assert.Equal("[+] Tactical", parsed[0].GetSlice(RadialSliceDirection.North).DisplayName);
        Assert.Equal("[+] Casual", parsed[0].GetSlice(RadialSliceDirection.NorthEast).DisplayName);
    }

    [Fact]
    public void ParseLayers_FromFlatMessageArray_PopulatesRootLayerSlices()
    {
        string json = """
            [
                "Message 1",
                "Message 2",
                "Message 3"
            ]
            """;

        var layers = QuickChatJsonHelper.ParseLayers(json);
        Assert.Single(layers);
        Assert.True(layers[0].IsRoot);
        Assert.Equal("Message 1", layers[0].GetSlice(RadialSliceDirection.North).MessageText);
        Assert.Equal("Message 2", layers[0].GetSlice(RadialSliceDirection.NorthEast).MessageText);
        Assert.Equal("Message 3", layers[0].GetSlice(RadialSliceDirection.East).MessageText);
    }

    [Fact]
    public void ParseMessages_FromLayersJson_ExtractsAllSliceMessages()
    {
        var layers = new List<QuickChatLayer>
        {
            QuickChatLayer.CreateDefaultLayer(1)
        };

        string json = QuickChatJsonHelper.ExportLayers(layers);
        var messages = QuickChatJsonHelper.ParseMessages(json);

        Assert.Equal(8, messages.Count);
        Assert.Contains("Moving to objective!", messages);
        Assert.Contains("Calling in Reinforcements!", messages);
    }

    [Fact]
    public void RadialSlice_DisplayName_PreservesLeadingSpacesWhenUsingMessageFallback()
    {
        var slice = new RadialSlice(RadialSliceDirection.North, sliceName: "", messageText: "   Attack target!   ");
        Assert.Equal("   Attack target!", slice.DisplayName);
    }

    [Fact]
    public void RadialSlice_DisplayName_WithMultiLineMessage_UsesFirstLineWhenSliceNameIsEmpty()
    {
        var slice = new RadialSlice(RadialSliceDirection.North, "", "Line 1\r\nLine 2\r\nLine 3");
        Assert.Equal("Line 1", slice.DisplayName);

        var sliceWithLongFirstLine = new RadialSlice(RadialSliceDirection.North, "", "Very long first line of message\nSecond line");
        Assert.Equal("Very long first l...", sliceWithLongFirstLine.DisplayName);

        var sliceWithLeadingBlanks = new RadialSlice(RadialSliceDirection.North, "", "\r\n  Follow me  \nSecond line");
        Assert.Equal("  Follow me", sliceWithLeadingBlanks.DisplayName);
    }

    [Fact]
    public void BabelConfig_RadialDialerResetOnDismiss_DefaultsToTrue()
    {
        var config = new BabelConfig();
        Assert.True(config.RadialDialerResetOnDismiss);
    }

    [Fact]
    public void BabelConfig_CreateDefaultLayers_ContainsSingleRootLayerWith8EmptySlots()
    {
        var layers = BabelConfig.CreateDefaultLayers();
        Assert.Single(layers);
        Assert.True(layers[0].IsRoot);
        Assert.Equal(8, layers[0].Slices.Count);

        foreach (var slice in layers[0].Slices)
        {
            Assert.Equal(RadialSlotType.Empty, slice.SlotType);
        }
    }

    [Fact]
    public void RadialSlice_PropertyChanged_FiresWhenPropertiesChange()
    {
        var slice = new RadialSlice(RadialSliceDirection.North, "Initial", "Initial message");
        var changedProperties = new List<string>();
        slice.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName != null) changedProperties.Add(e.PropertyName);
        };

        slice.MessageText = "Updated message";
        Assert.Contains(nameof(RadialSlice.MessageText), changedProperties);
        Assert.Contains(nameof(RadialSlice.DisplayName), changedProperties);

        changedProperties.Clear();
        slice.SliceName = "Updated Name";
        Assert.Contains(nameof(RadialSlice.SliceName), changedProperties);
        Assert.Contains(nameof(RadialSlice.DisplayName), changedProperties);

        changedProperties.Clear();
        slice.Direction = RadialSliceDirection.East;
        Assert.Contains(nameof(RadialSlice.Direction), changedProperties);

        changedProperties.Clear();
        slice.Shortcut = "NumPad6";
        Assert.Contains(nameof(RadialSlice.Shortcut), changedProperties);
    }

    [Fact]
    public void QuickChatLayer_PropertyChanged_FiresWhenNameOrColorChanges()
    {
        var layer = new QuickChatLayer("Layer 1", "#FFC800");
        var changedProperties = new List<string>();
        layer.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName != null) changedProperties.Add(e.PropertyName);
        };

        layer.Name = "Custom Tactical";
        Assert.Contains(nameof(QuickChatLayer.Name), changedProperties);

        changedProperties.Clear();
        layer.Color = "#50A0FF";
        Assert.Contains(nameof(QuickChatLayer.Color), changedProperties);
    }
}
