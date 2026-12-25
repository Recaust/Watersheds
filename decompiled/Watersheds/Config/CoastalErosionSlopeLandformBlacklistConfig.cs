using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using Newtonsoft.Json;

namespace Watersheds.Config;

public class CoastalErosionSlopeLandformBlacklistConfig
{
	[JsonPropertyName("Description")]
	public string Description { get; } = "List of landforms that fade out the coastal erosion slope. Right now its just Terra Prety's water landforms. Let me know if theres another mod's water landforms that shouldn't be lifted above sealevel, i'll add it to this list.";

	[JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
	public List<string> BlacklistedLandforms { get; set; }

	public CoastalErosionSlopeLandformBlacklistConfig()
	{
		int num = 79;
		List<string> list = new List<string>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<string> span = CollectionsMarshal.AsSpan(list);
		span[0] = "abridgedsmoothrotundgentleslopeslake";
		span[1] = "abridgedrockyrotundgentleslopeslake";
		span[2] = "abridgedsmoothrotundfoothillslake";
		span[3] = "abridgedrockyrotundfoothillslake";
		span[4] = "abridgedsmoothconcaveflatlandslake";
		span[5] = "abridgedsmoothconcavelowlandslake";
		span[6] = "abridgedsmoothconcaveplainslake";
		span[7] = "abridgedsmoothconcavegentleslopeslake";
		span[8] = "abridgedrockyconcavegentleslopeslake";
		span[9] = "abridgedsmoothconcavefoothillslake";
		span[10] = "abridgedrockyconcavefoothillslake";
		span[11] = "broadsmoothrotundgentleslopeslake";
		span[12] = "broadrockyrotundgentleslopeslake";
		span[13] = "broadsmoothrotundfoothillslake";
		span[14] = "broadrockyrotundfoothillslake";
		span[15] = "broadrockyrotundgrandhillslake";
		span[16] = "broadsmoothconcaveflatlandslake";
		span[17] = "broadsmoothconcavelowlandslake";
		span[18] = "broadsmoothconcaveplainslake";
		span[19] = "broadsmoothconcavegentleslopeslake";
		span[20] = "broadrockyconcavegentleslopeslake";
		span[21] = "broadsmoothconcavefoothillslake";
		span[22] = "broadrockyconcavefoothillslake";
		span[23] = "broadrockyconcavegrandhillslake";
		span[24] = "vastsmoothrotundgentleslopeslake";
		span[25] = "vastrockyrotundgentleslopeslake";
		span[26] = "vastsmoothrotundfoothillslake";
		span[27] = "vastrockyrotundfoothillslake";
		span[28] = "vastrockyrotundgrandhillslake";
		span[29] = "vastsmoothconcaveflatlandslake";
		span[30] = "vastsmoothconcavelowlandslake";
		span[31] = "vastsmoothconcaveplainslake";
		span[32] = "vastsmoothconcavegentleslopeslake";
		span[33] = "vastrockyconcavegentleslopeslake";
		span[34] = "vastsmoothconcavefoothillslake";
		span[35] = "vastrockyconcavefoothillslake";
		span[36] = "vastrockyconcavegrandhillslake";
		span[37] = "vastrockyconcaveglorioushillslake";
		span[38] = "endlesssmoothrotundgentleslopeslake";
		span[39] = "endlessrockyrotundgentleslopeslake";
		span[40] = "endlesssmoothrotundfoothillslake";
		span[41] = "endlessrockyrotundfoothillslake";
		span[42] = "endlessrockyrotundgrandhillslake";
		span[43] = "endlesssmoothconcaveflatlandslake";
		span[44] = "endlesssmoothconcavelowlandslake";
		span[45] = "endlesssmoothconcaveplainslake";
		span[46] = "endlesssmoothconcavegentleslopeslake";
		span[47] = "endlessrockyconcavegentleslopeslake";
		span[48] = "endlesssmoothconcavefoothillslake";
		span[49] = "endlessrockyconcavefoothillslake";
		span[50] = "endlessrockyconcavegrandhillslake";
		span[51] = "endlessrockyconcaveglorioushillslake";
		span[52] = "endlessrockyconcavegigantichillslake";
		span[53] = "endlessrockyconcaveimmortalhillslake";
		span[54] = "eternalmajorplateaulake";
		span[55] = "eternalmagnificentplateaulake";
		span[56] = "eternalmonumentalplateaulake";
		span[57] = "eternalmonstrousplateaulake";
		span[58] = "smallterraceslake";
		span[59] = "mediumterraceslake";
		span[60] = "coagulatedflatlandslake";
		span[61] = "abridgedflatlandslake";
		span[62] = "coagulatedlowlandslake";
		span[63] = "abridgedlowlandslake";
		span[64] = "atomicbogsthin";
		span[65] = "atomicbogsaverage";
		span[66] = "atomicbogsthick";
		span[67] = "fracturedbogsthin";
		span[68] = "fracturedbogsaverage";
		span[69] = "fracturedbogsthick";
		span[70] = "coagulatedwetlands";
		span[71] = "abridgedwetlands";
		span[72] = "broadwetlands";
		span[73] = "vastwetlands";
		span[74] = "fracturedpondpatches";
		span[75] = "coagulatedpondpatches";
		span[76] = "abridgedpondpatches";
		span[77] = "broadpondpatches";
		span[78] = "shallowsea";
		BlacklistedLandforms = list;
		base._002Ector();
	}
}
