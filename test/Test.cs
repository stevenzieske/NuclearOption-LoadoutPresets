using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LoadoutPresets;

var failed = 0;
void Check(bool ok, string what) { if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }

var dir = Directory.CreateTempSubdirectory().FullName;
var path = Path.Combine(dir, "presets.json");

var store = Store.Load(path, out var warning);
Check(warning == null && store.Aircraft.Count == 0, "missing file is an empty store");

var plane = store.For("jet");
Check(plane.RadarFor(null), "radar is on unless said otherwise");

Preset Make(string name) => new Preset { Name = name, Mounts = new List<PresetMount> { new PresetMount { Mount = "aam" }, new PresetMount { Mount = "pallet", Cargo = new List<string> { "truck", "truck" } } } };

Check(plane.Add(Make("  Air ")) == null && plane.Find("air") != null, "add trims, find ignores case");
Check(plane.Add(Make("AIR")) != null, "names are unique");
Check(plane.Add(Make("   ")) != null, "empty name refused");
Check(plane.Add(Make(new string('x', 33))) != null, "long name refused");
Check(plane.Add(Make("<size=900>")) == null && plane.Find("size=900") != null, "rich text brackets are dropped");
Check(plane.UniqueName("Air") == "Air 2", "unique name");
Check(plane.UniqueName(new string('x', 32)).Length <= 32, "unique name stays short");

plane.ToggleStar(plane.Find("air"), _ => null);
Check(plane.Rename("air", "Strike") == null && plane.Find("strike").Star, "rename keeps the star");
Check(plane.Rename("Strike", "strike") == null, "rename may change case");
Check(plane.Rename("strike", "size=900") != null, "rename onto another refused");

plane.RadarOn = false;
var strike = plane.Find("strike");
Check(!plane.RadarFor(strike), "preset follows the aircraft");
strike.RadarOn = true;
Check(plane.RadarFor(strike), "preset overrides the aircraft");

Check(strike.SameMounts(Make("other").Mounts), "same mounts");
var other = Make("other").Mounts;
other[1].Cargo.RemoveAt(0);
Check(!strike.SameMounts(other), "cargo counts");

Preset Now(float fuel = 1f, string livery = "Camo") { var p = Make("now"); p.Fuel = fuel; p.Livery = livery; return p; }
Check(!strike.ChangedBy(Now()), "same loadout is unchanged, a preset without livery ignores it");
Check(!strike.ChangedBy(Now(fuel: 0.9999f)), "a rounding step of the fuel slider is no change");
Check(strike.ChangedBy(Now(fuel: 0.9f)), "fuel counts");
var swapped = Now(); swapped.Mounts[0].Mount = "bomb";
Check(strike.ChangedBy(swapped), "a weapon counts");
var longer = Now(); longer.Mounts.Add(new PresetMount());
Check(!strike.ChangedBy(longer), "an extra empty hardpoint is no change");
strike.Livery = "Black";
Check(strike.ChangedBy(Now()), "a saved livery counts");
strike.Livery = null;

store.Save(path);
store.Save(path);
var again = Store.Load(path, out warning).For("jet");
Check(warning == null && again.Find("strike").Star && !again.RadarOn && again.Find("strike").SameMounts(strike.Mounts), "round trip");

plane.Delete("STRIKE");
Check(plane.Find("strike") == null && plane.Starred(null, _ => null) == null, "delete removes the star");

// Factions: what only one side has decides whose preset it is.
string Only(string unit) => unit == "hlt" ? "BDF" : unit == "msv" ? "PALA" : null;
Check(Factions.Of(new[] { "common" }, Only) == null, "shared units give no faction");
Check(Factions.Of(new[] { "common", "hlt", "hlt" }, Only) == "BDF", "one side's unit gives its faction");
Check(Factions.Of(new[] { "hlt", "msv" }, Only) == null, "a mix belongs to neither");

var stars = new AircraftPresets();
Preset Load(string name, string unit) => new Preset { Name = name, Mounts = new List<PresetMount> { new PresetMount { Mount = "pallet", Cargo = new List<string> { unit } } } };
var blue = Load("blue", "hlt"); var red = Load("red", "msv"); var any = Load("any", "common");
stars.Add(blue); stars.Add(red); stars.Add(any);
string Side(Preset preset) => Factions.Of(preset.Mounts.SelectMany(m => m.Cargo), Only);
stars.ToggleStar(blue, Side);
stars.ToggleStar(red, Side);
Check(stars.Starred("BDF", Side) == blue && stars.Starred("PALA", Side) == red, "one star per faction");
stars.ToggleStar(any, Side);
Check(stars.Starred("BDF", Side) == any && !blue.Star && !red.Star, "a preset for both sides replaces both stars");
stars.ToggleStar(blue, Side);
Check(stars.Starred("BDF", Side) == blue && stars.Starred("PALA", Side) == any, "a side's star wins over the common one");
stars.ToggleStar(blue, Side);
Check(!blue.Star && stars.Starred("BDF", Side) == any, "toggle off");
stars.ToggleStar(any, Side);
stars.ToggleStar(blue, Side);
blue.Mounts[0].Cargo[0] = "msv";
Check(stars.Starred("BDF", Side) == null && stars.Starred("PALA", Side) == blue, "the star follows the cargo to the other side");

// Blue's star is on PALA now; starring it beside an older PALA star must not leave two.
red.Star = true;
stars.KeepOneStar(blue, Side);
Check(blue.Star && !red.Star, "a preset that changed sides takes over that side's star");

File.WriteAllText(path, "{\"aircraft\":{\"jet\":{\"default\":\"A\",\"presets\":[{\"name\":\"a\"}]}}}");
Check(Store.Load(path, out warning).For("jet").Find("a").Star, "a star saved by name is taken over");

// Battery setups: radar and launcher first, then fire control, then launchers while there is room.
var weight = new Dictionary<string, int> { ["HLT-R"] = 20, ["Truck2-R"] = 20, ["HLT-FC"] = 20, ["Truck2-FC"] = 20, ["SAMTrailer1"] = 18, ["Truck2-RSAM"] = 18, ["RadarContainer1"] = 6, ["SAMTurret1"] = 6 };
string SideOf(string unit) => unit == "Truck2-R" || unit == "Truck2-FC" ? "PALA" : unit == "HLT-FC" ? "BDF" : null;
string Setup(string opened, string side, params int[] limits)
{
    var bays = Battery.Of(opened).Fill(opened, side, SideOf, limits.Length, (bay, held, unit) => held.Sum(k => weight[k]) + weight[unit] <= limits[bay]);
    return bays == null ? null : string.Join(" | ", bays.Select(b => string.Join(",", b)));
}
Check(Battery.Of("MBT") == null, "a tank is no part of a battery");
Check(Setup("Truck2-R", "PALA", 100) == "Truck2-R,SAMTrailer1,Truck2-FC,SAMTrailer1,SAMTrailer1", "a full long range battery");
Check(Setup("Truck2-RSAM", null, 60) == "HLT-R,Truck2-RSAM,HLT-FC", "the opened launcher is the one used");
Check(Setup("HLT-R", "PALA", 60) == "HLT-R,SAMTrailer1,Truck2-FC", "partners follow the preset's side");
Check(Setup("SAMTrailer1", null, 40) == "HLT-R,SAMTrailer1", "fire control is left out when it does not fit");
Check(Setup("SAMTurret1", null, 10, 10) == "RadarContainer1 | SAMTurret1", "bays share a battery");
Check(Setup("RadarContainer1", null, 10) == null, "radar alone is no setup");

// Names carry the faction of their cargo; the other faction gets a copy under the same name.
Check(Factions.Side("AFV8_APC") == "BDF" && Factions.Side("Truck2-R") == "PALA" && Factions.Side("HLT-R") == null, "who has what");
Check(Factions.Swap("AFV8_APC", "PALA") == "Linebreaker_APC" && Factions.Swap("Linebreaker_SAM", "BDF") == "AFV8_SAM", "vehicles swap both ways");
Check(Factions.Swap("Truck2-R", "BDF") == "HLT-R" && Factions.Swap("HLT-R", "PALA") == "HLT-R" && Factions.Swap("LCV45", "PALA") == "LCV45", "shared units stay");
Check(Factions.Bare("[BDF] [PALA] Air") == "Air" && Factions.Bare("[x] Air") == "[x] Air" && Factions.Named("Air", "PALA") == "[PALA] Air", "prefixes");
var both = Load("both", "AFV8_SAM");
Check(!Factions.Mixed(both), "one faction's vehicle is not mixed");
both.Mounts[0].Cargo.Add("Truck2-R");
Check(Factions.Mixed(both), "both factions' are");
var named = new AircraftPresets();
var sam = Load("[PALA] site", "AFV8_SAM");
Check(named.Add(sam) == null && sam.Name == "[BDF] site", "the prefix comes from the cargo, not from typing");
var copy = Load("site", "Linebreaker_SAM");
Check(named.Add(copy) == null && copy.Name == "[PALA] site", "both factions can use a name");
Check(named.Twin(sam) == copy && named.Twin(copy) == sam, "they are each other's twin");
Check(named.Rename(sam.Name, "[PALA] base") == null && sam.Name == "[BDF] base" && named.Twin(sam) == null, "rename keeps the prefix");
sam.Mounts[0].Cargo[0] = "HLT-R";
named.Retag(sam);
Check(sam.Name == "base", "no faction vehicle, no prefix");
sam.Mounts[0].Cargo[0] = "Truck2-R";
named.Retag(sam);
Check(sam.Name == "[PALA] base", "and it comes back");
Check(named.Add(Load(new string('x', 32), "AFV8_SAM")) == null, "the prefix does not count against the length");
var long2 = named.UniqueName(Factions.Named(new string('x', 32), "BDF"));
Check(Factions.Bare(long2).Length <= 32 && long2.StartsWith("[BDF] ") && named.Find(long2) == null, "unique names stay short behind a prefix");
File.WriteAllText(path, "{\"aircraft\":{\"jet\":{\"presets\":[{\"name\":\"old\",\"mounts\":[{\"cargo\":[\"HLT-M\"]}]}]}}}");
Check(Store.Load(path, out warning).For("jet").Find("[BDF] old") != null, "saved presets get their prefix on load");

File.WriteAllText(path, "{ not json");
var broken = Store.Load(path, out warning);
Check(warning != null && broken.Aircraft.Count == 0 && File.ReadAllText(path + ".broken") == "{ not json", "broken file is kept aside");

File.WriteAllText(path, "{\"aircraft\":{\"jet\":{\"presets\":[null,{\"name\":\"a\",\"mounts\":[null,{\"cargo\":null}]}]},\"x\":null}}");
var holes = Store.Load(path, out warning);
Check(holes.For("jet").Presets.Count == 1 && holes.For("jet").Find("a").Mounts.Count == 2 && holes.For("jet").Find("a").Mounts[0].Cargo.Count == 0 && holes.For("x").Presets.Count == 0, "nulls in the file are filled in");

// Export and import: files from others only ever add.
Preset Site(string name, string unit, float fuel = 1f) => new Preset { Name = name, Fuel = fuel, Star = true, Mounts = new List<PresetMount> { new PresetMount { Mount = "pallet", Cargo = new List<string> { unit } } } };
var from = new Store();
from.For("jet").Add(Site("AA", "AFV8_SAM"));
from.For("jet").Add(Site("AA", "Linebreaker_SAM"));
var exported = Exchange.One(from, "jet", from.For("jet").Find("[BDF] AA")).Text();
var to = new Store();
var left = new List<string>();
List<(string Aircraft, Preset Preset)> Plan(string text) => Exchange.Plan(to, Exchange.Read(text), a => a == "jet", m => m == "pallet", u => u != "gone", (a, bay, held, u) => held.Count < 2, left);
var planned = Plan(exported);
Check(planned.Count == 2 && to.Aircraft.Count == 0 && planned.All(p => !p.Preset.Star), "the preset and its copy, no stars, nothing written yet");
Exchange.Apply(to, planned);
Check(to.For("jet").Find("[BDF] AA") != null && to.For("jet").Find("[PALA] AA") != null && Plan(exported).Count == 0, "the same file adds nothing twice");
from.For("jet").Find("[BDF] AA").Fuel = from.For("jet").Find("[PALA] AA").Fuel = 0.5f;
var numbered = Plan(from.Text());
Check(numbered.Select(p => p.Preset.Name).OrderBy(n => n).SequenceEqual(new[] { "[BDF] AA 2", "[PALA] AA 2" }), "a different preset of the name gets a number, the pair the same one");
Exchange.Apply(to, numbered);
Check(Plan(from.Text()).Count == 0, "numbered ones are recognised");
to.For("jet").Add(Site("A 2", "common"));
Check(Plan("{\"aircraft\":{\"jet\":{\"presets\":[{\"name\":\"Anti air\",\"fuel\":1,\"mounts\":[{\"mount\":\"pallet\",\"cargo\":[\"common\"]}]}]}}}").Count == 1, "a like-named preset is not an earlier import");
left.Clear();
var odd = new Store();
odd.For("ufo").Add(Site("far", "x"));
odd.For("jet").Add(Site("less", "gone"));
var mix = Site("mix", "AFV8_SAM"); mix.Mounts[0].Cargo.Add("Truck2-R"); odd.For("jet").Presets.Add(mix);
planned = Plan(odd.Text());
Check(planned.Count == 1 && planned[0].Preset.Name == "less" && planned[0].Preset.Mounts[0].Cargo.Count == 0 && left.Count == 3, "what the game does not know, or mixes, is left out and said");
var full = Site("heap", "common", 7f); full.Mounts[0].Cargo.AddRange(new[] { "common", "common" });
var heap = new Store(); heap.For("jet").Presets.Add(full);
left.Clear();
planned = Plan(heap.Text());
Check(planned[0].Preset.Mounts[0].Cargo.Count == 2 && planned[0].Preset.Fuel == 1f && left.Count == 1, "what does not fit is left out, fuel stays a share");
Check(Exchange.Read("hello") == null && Exchange.Read("[1]") == null && Plan("{}").Count == 0, "other text adds nothing");

// Default presets: seeded once without touching what is there, restored on request.
var shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "defaults.json"));
Store Shipped() => Exchange.Read(shipped);
var all = Shipped().Aircraft.SelectMany(a => a.Value.Presets.Select(p => (a.Key, p))).ToList();
Check(Shipped().Aircraft.Count == 15 && Shipped().Aircraft.All(a => a.Value.Presets.Count >= 2), "every aircraft has a couple");
Check(all.All(x => !Factions.Mixed(x.p)) && all.Select(x => x.Key + "|" + x.p.Name.ToLowerInvariant()).Distinct().Count() == all.Count
    && all.All(x => Factions.Named(Factions.Bare(x.p.Name), Factions.Side(x.p)) == x.p.Name), "one faction each, unique names, the right prefix");
var fresh = new Store();
fresh.For("COIN").Add(Make("Close Support"));
Exchange.Restore(fresh, Shipped(), overwrite: false);
Check(fresh.For("COIN").Find("Close Support").SameMounts(Make("x").Mounts) && fresh.For("COIN").Find("Light Bomber") != null, "seeding adds, never overwrites");
var kept = fresh.For("COIN").Find("Close Support"); kept.Star = true;
fresh.For("COIN").Delete("Light Bomber");
fresh.For("COIN").Add(Make("mine"));
Check(Exchange.Differing(fresh, Shipped()).SequenceEqual(new[] { "Close Support" }), "what a restore would reset");
Exchange.Restore(fresh, Shipped(), overwrite: true);
Check(kept.Star && Exchange.Differing(fresh, Shipped()).Count == 0 && fresh.For("COIN").Find("Light Bomber") != null && fresh.For("COIN").Find("mine") == null,
    "restore resets and re-adds defaults, keeps the star, removes other presets");
fresh.For("COIN").Add(Make("mine"));
fresh.For("modded").Add(Make("theirs"));
Check(Exchange.Extra(fresh, Shipped()).SequenceEqual(new[] { "mine", "theirs" }), "what a restore would remove");
Exchange.Restore(fresh, Shipped(), overwrite: false);
Check(fresh.For("COIN").Find("mine") != null, "seeding removes nothing");
Exchange.Restore(fresh, Shipped(), overwrite: true);
Check(Exchange.Extra(fresh, Shipped()).Count == 0 && fresh.For("modded").Presets.Count == 0, "only defaults are left");
Check(Exchange.FileName(" a/b\\c:d*e?f\"g<h>i|j. ") == "a_b_c_d_e_f_g_h_i_j" && Exchange.FileName(" .. ") == "" && Exchange.FileName("[BDF] AA") == "[BDF] AA", "file names");

// The folder browser's shortcuts.
var home = Path.Combine(dir, "home");
foreach (var sub in new[] { "Dokumente", "Downloads" }) Directory.CreateDirectory(Path.Combine(home, sub));
var places = Places.List(name => name == "WINEHOMEDIR" ? "\\??\\" + home : "elsewhere", Path.Combine(dir, "presets"));
Check(places.Select(p => p.Name).SequenceEqual(new[] { "Home", "Documents", "Downloads", "Mod folder", "Computer" }) && places[1].Path == Path.Combine(home, "Dokumente"),
    "under Proton the Linux home and its folders; only the ones there are");
Check(Places.List(name => name == "USERPROFILE" ? home : null, "x")[0].Path == home, "on Windows the user profile");
Check(Places.List(_ => null, "x").Select(p => p.Name).SequenceEqual(new[] { "Mod folder", "Computer" }), "no home found");

Directory.Delete(dir, true);
Console.WriteLine(failed == 0 ? "all checks passed" : failed + " failed");
return failed == 0 ? 0 : 1;
