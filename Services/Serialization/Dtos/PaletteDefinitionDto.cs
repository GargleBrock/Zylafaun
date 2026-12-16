using System.Collections.Generic;

namespace Zylafaun.Services.Serialization.Dtos;

/// <summary>
/// One saved LOCAL palette (ruling D252): its name, the physical specification its
/// buttons meet, and its buttons in flow order. No size is written — the palette
/// control takes its height and width from whatever hosts it — and no copy of any
/// attribute is written, because a button holds a reference only.
/// </summary>
public class PaletteDefinitionDto
{
    /// <summary>The palette's identity within the composition.</summary>
    public string Name { get; set; } = "";

    /// <summary>The height every button on this palette takes.</summary>
    public double ButtonHeight { get; set; }

    /// <summary>Whether the user may add buttons to this palette while using it.</summary>
    public bool IsUserExtensible { get; set; }

    /// <summary>The buttons, in the order they flow into the lanes.</summary>
    public List<PaletteReferenceDto> Buttons { get; set; } = [];
}

/// <summary>
/// One saved palette button: the reference it holds to its attribute. The scope is
/// written by enum NAME, not by number, so adding a member to the enum cannot silently
/// repoint a saved button.
/// </summary>
public class PaletteReferenceDto
{
    /// <summary>"System" or "Local" — which tree the attribute lives in.</summary>
    public string Scope { get; set; } = "System";

    /// <summary>The attribute's name.</summary>
    public string TargetId { get; set; } = "";
}
