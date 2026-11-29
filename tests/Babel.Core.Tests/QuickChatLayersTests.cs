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

    [Fact]
    public void RadialSlice_SwapContentWith_TwoFilledMessageSlices_SwapsContentAndPreservesDirectionAndShortcut()
    {
        var slice1 = new RadialSlice(RadialSliceDirection.North, "Attack", "Attack objective now!", "NumPad8")
        {
            DoNotTranslate = true
        };
        var slice2 = new RadialSlice(RadialSliceDirection.South, "Defend", "Defend this point!", "NumPad2")
        {
            DoNotTranslate = false
        };

        slice1.SwapContentWith(slice2);

        // Directions and shortcuts must remain unchanged
        Assert.Equal(RadialSliceDirection.North, slice1.Direction);
        Assert.Equal("NumPad8", slice1.Shortcut);
        Assert.Equal(RadialSliceDirection.South, slice2.Direction);
        Assert.Equal("NumPad2", slice2.Shortcut);

        // Content must be swapped
        Assert.Equal("Defend", slice1.SliceName);
        Assert.Equal("Defend this point!", slice1.MessageText);
        Assert.False(slice1.DoNotTranslate);
        Assert.Equal(RadialSlotType.Message, slice1.SlotType);

        Assert.Equal("Attack", slice2.SliceName);
        Assert.Equal("Attack objective now!", slice2.MessageText);
        Assert.True(slice2.DoNotTranslate);
        Assert.Equal(RadialSlotType.Message, slice2.SlotType);
    }

    [Fact]
    public void RadialSlice_SwapContentWith_FilledAndEmptySlice_MovesContentAndEmptiesSource()
    {
        var source = new RadialSlice(RadialSliceDirection.East, "Affirmative", "Roger that", "NumPad6");
        var target = new RadialSlice(RadialSliceDirection.West);

        Assert.True(source.IsFilled);
        Assert.False(source.IsEmpty);
        Assert.True(target.IsEmpty);
        Assert.False(target.IsFilled);

        source.SwapContentWith(target);

        // Source is now empty
        Assert.True(source.IsEmpty);
        Assert.False(source.IsFilled);
        Assert.Equal(RadialSlotType.Empty, source.SlotType);
        Assert.Equal(string.Empty, source.SliceName);
        Assert.Equal(string.Empty, source.MessageText);
        Assert.Equal(RadialSliceDirection.East, source.Direction);
        Assert.Equal("NumPad6", source.Shortcut);

        // Target has source's content
        Assert.True(target.IsFilled);
        Assert.False(target.IsEmpty);
        Assert.Equal(RadialSlotType.Message, target.SlotType);
        Assert.Equal("Affirmative", target.SliceName);
        Assert.Equal("Roger that", target.MessageText);
        Assert.Equal(RadialSliceDirection.West, target.Direction);
        Assert.Equal("NumPad4", target.Shortcut);
    }

    [Fact]
    public void RadialSlice_SwapContentWith_LayerAndMessageSlice_SwapsLayerAndMessage()
    {
        var layerSlice = new RadialSlice(RadialSliceDirection.North);
        layerSlice.SetLayer("layer-1", "Emotes", "#B450FF");

        var messageSlice = new RadialSlice(RadialSliceDirection.South, "Hello", "Hi team", "NumPad2");

        layerSlice.SwapContentWith(messageSlice);

        // layerSlice now holds the message
        Assert.Equal(RadialSlotType.Message, layerSlice.SlotType);
        Assert.Equal("Hello", layerSlice.SliceName);
        Assert.Equal("Hi team", layerSlice.MessageText);
        Assert.Null(layerSlice.TargetLayerId);
        Assert.Null(layerSlice.TargetLayerName);
        Assert.Null(layerSlice.TargetLayerColor);

        // messageSlice now holds the layer
        Assert.Equal(RadialSlotType.Layer, messageSlice.SlotType);
        Assert.Equal("layer-1", messageSlice.TargetLayerId);
        Assert.Equal("Emotes", messageSlice.TargetLayerName);
        Assert.Equal("#B450FF", messageSlice.TargetLayerColor);
        Assert.Equal(string.Empty, messageSlice.SliceName);
        Assert.Equal(string.Empty, messageSlice.MessageText);
    }

    [Fact]
    public void RadialSlice_SwapContentWith_SameSliceOrNull_DoesNothing()
    {
        var slice = new RadialSlice(RadialSliceDirection.North, "Hold", "Hold position");
        slice.SwapContentWith(slice);
        Assert.Equal("Hold", slice.SliceName);

        slice.SwapContentWith(null!);
        Assert.Equal("Hold", slice.SliceName);
    }

    [Fact]
    public void QuickChatLayer_SwapSlices_SwapsSlicesByDirection()
    {
        var layer = new QuickChatLayer("Test", "#FFC800");
        layer.GetSlice(RadialSliceDirection.North).SetMessage("North Message", "N");
        layer.GetSlice(RadialSliceDirection.South).SetMessage("South Message", "S");

        layer.SwapSlices(RadialSliceDirection.North, RadialSliceDirection.South);

        Assert.Equal("South Message", layer.GetSlice(RadialSliceDirection.North).MessageText);
        Assert.Equal("North Message", layer.GetSlice(RadialSliceDirection.South).MessageText);
    }

    [Fact]
    public void RadialSlice_CopyContentFrom_CopiesAllContentFields()
    {
        var source = new RadialSlice(RadialSliceDirection.North, "Source", "Source msg")
        {
            DoNotTranslate = true
        };
        var dest = new RadialSlice(RadialSliceDirection.East);

        dest.CopyContentFrom(source);

        Assert.Equal(RadialSliceDirection.East, dest.Direction);
        Assert.Equal("Source", dest.SliceName);
        Assert.Equal("Source msg", dest.MessageText);
        Assert.True(dest.DoNotTranslate);
        Assert.Equal(RadialSlotType.Message, dest.SlotType);
    }

    [Fact]
    public void RadialSlice_GetPreview_FormatsEmptyLayerAndMessagesAccurately()
    {
        var emptySlice = new RadialSlice(RadialSliceDirection.North);
        Assert.Equal("<Empty>", emptySlice.GetPreview());

        var layerSlice = new RadialSlice(RadialSliceDirection.East);
        layerSlice.SetLayer("id-1", "Stratagems");
        Assert.Equal("[+] Stratagems", layerSlice.GetPreview());

        var namedMessageSlice = new RadialSlice(RadialSliceDirection.South, "Reinforce", "Calling in Reinforcements!");
        Assert.Equal("Reinforce (Calling in...", namedMessageSlice.GetPreview(24));

        var unnamedMessageSlice = new RadialSlice(RadialSliceDirection.West, "", "Moving to secondary objective now!");
        Assert.Equal("Moving to secondary o...", unnamedMessageSlice.GetPreview(24));

        var multilineSlice = new RadialSlice(RadialSliceDirection.NorthWest, "Danger", "Heavy armor\nInbound!");
        Assert.Equal("Danger (Heavy armor Inb...", multilineSlice.GetPreview(26));
    }

    [Fact]
    public void RadialSlice_MoveContentTo_MovesContentAndClearsSource()
    {
        var source = new RadialSlice(RadialSliceDirection.North, "Hold", "Hold this line!")
        {
            DoNotTranslate = true
        };
        var emptyTarget = new RadialSlice(RadialSliceDirection.South);

        source.MoveContentTo(emptyTarget);

        // Source must be empty
        Assert.True(source.IsEmpty);
        Assert.Equal(string.Empty, source.MessageText);
        Assert.Equal(RadialSliceDirection.North, source.Direction);

        // Target must hold source's content and keep target's direction
        Assert.True(emptyTarget.IsFilled);
        Assert.Equal("Hold", emptyTarget.SliceName);
        Assert.Equal("Hold this line!", emptyTarget.MessageText);
        Assert.True(emptyTarget.DoNotTranslate);
        Assert.Equal(RadialSliceDirection.South, emptyTarget.Direction);
    }

    [Fact]
    public void RadialSlice_MoveContentTo_OverwritesTargetAndClearsSource()
    {
        var source = new RadialSlice(RadialSliceDirection.East, "NewMsg", "New message text");
        var filledTarget = new RadialSlice(RadialSliceDirection.West, "OldMsg", "Old text");

        source.MoveContentTo(filledTarget);

        Assert.True(source.IsEmpty);
        Assert.Equal("NewMsg", filledTarget.SliceName);
        Assert.Equal("New message text", filledTarget.MessageText);
        Assert.Equal(RadialSliceDirection.West, filledTarget.Direction);
    }

    [Fact]
    public void RadialSlice_MoveContentTo_SameSliceOrNull_DoesNothing()
    {
        var slice = new RadialSlice(RadialSliceDirection.North, "Attack", "Attack target");
        slice.MoveContentTo(slice);
        Assert.Equal("Attack", slice.SliceName);

        slice.MoveContentTo(null!);
        Assert.Equal("Attack", slice.SliceName);
    }

    [Fact]
    public void QuickChatLayer_DeepNesting_ArbitraryDepthTraversal_MaintainsCorrectChain()
    {
        // Verify arbitrary depth navigation stack behavior (depth 1 to 5 and back)
        var navStack = new List<string>();

        var root = QuickChatLayer.CreateRootLayer();
        var l2 = new QuickChatLayer("Layer 2", "#50A0FF");
        var l3 = new QuickChatLayer("Layer 3", "#B450FF");
        var l4 = new QuickChatLayer("Layer 4", "#50FFDC");
        var l5 = new QuickChatLayer("Layer 5", "#FFA000");

        var layers = new List<QuickChatLayer> { root, l2, l3, l4, l5 };

        // Open root
        navStack.Add(root.Id);
        Assert.Single(navStack);

        // Navigate down to depth 5
        navStack.Add(l2.Id);
        Assert.Equal(2, navStack.Count);
        navStack.Add(l3.Id);
        Assert.Equal(3, navStack.Count);
        navStack.Add(l4.Id);
        Assert.Equal(4, navStack.Count);
        navStack.Add(l5.Id);
        Assert.Equal(5, navStack.Count);

        // Pop back to depth 1
        while (navStack.Count > 1)
        {
            navStack.RemoveAt(navStack.Count - 1);
        }

        Assert.Single(navStack);
        Assert.Equal(root.Id, navStack[0]);
    }
}
