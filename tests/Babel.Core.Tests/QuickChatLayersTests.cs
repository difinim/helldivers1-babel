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
        Assert.Equal(8, layer.Slices.Count);

        var north = layer.GetSlice(RadialSliceDirection.North);
        Assert.Equal("Moving to objective!", north.MessageText);
        Assert.Equal("Objective", north.SliceName);
        Assert.Equal("Objective", north.DisplayName);
        Assert.Equal("NumPad8", north.Shortcut);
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
    public void ExportAndParseLayers_RoundTrip_PreservesAllProperties()
    {
        var layers = new List<QuickChatLayer>
        {
            QuickChatLayer.CreateDefaultLayer(1, "Tactical", "#FFC800"),
            QuickChatLayer.CreateDefaultLayer(2, "Casual", "#50A0FF")
        };

        string json = QuickChatJsonHelper.ExportLayers(layers);
        Assert.NotNull(json);

        var parsed = QuickChatJsonHelper.ParseLayers(json);
        Assert.Equal(2, parsed.Count);
        Assert.Equal("Tactical", parsed[0].Name);
        Assert.Equal("#FFC800", parsed[0].Color);
        Assert.Equal(8, parsed[0].Slices.Count);
        Assert.Equal("Casual", parsed[1].Name);
        Assert.Equal("#50A0FF", parsed[1].Color);
    }

    [Fact]
    public void ParseLayers_FromFlatMessageArray_PopulatesLayerSlices()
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
}
