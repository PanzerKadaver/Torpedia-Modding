using Torpedia.Audio;

namespace AdvancedHullEquipment;

/// <summary>
/// The tag of Data/StartTheGameWithTorpediaML.xml. The game started without TorpediaML reads the mod's data but not its code. It
/// does not know this tag then, so it turns the whole mod off for the session, instead of running half of it, and shows the tag
/// and the path of the file, whose name tells the player what to do.
/// Its base class is only one that the game can keep and that does nothing by itself.
/// </summary>
public sealed class AdvancedHullEquipmentNeedsTorpediaML : SoundPriorityDef;
