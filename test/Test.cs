using System;
using System.Collections.Generic;
using System.IO;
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

plane.Default = "Air";
Check(plane.Rename("air", "Strike") == null && plane.Default == "Strike", "rename keeps the star");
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
Check(warning == null && again.Default == "strike" && !again.RadarOn && again.Find("strike").SameMounts(strike.Mounts), "round trip");

plane.Delete("STRIKE");
Check(plane.Find("strike") == null && plane.Default == null, "delete removes the star");

File.WriteAllText(path, "{ not json");
var broken = Store.Load(path, out warning);
Check(warning != null && broken.Aircraft.Count == 0 && File.ReadAllText(path + ".broken") == "{ not json", "broken file is kept aside");

File.WriteAllText(path, "{\"aircraft\":{\"jet\":{\"presets\":[null,{\"name\":\"a\",\"mounts\":[null,{\"cargo\":null}]}]},\"x\":null}}");
var holes = Store.Load(path, out warning);
Check(holes.For("jet").Presets.Count == 1 && holes.For("jet").Find("a").Mounts.Count == 2 && holes.For("jet").Find("a").Mounts[0].Cargo.Count == 0 && holes.For("x").Presets.Count == 0, "nulls in the file are filled in");

Directory.Delete(dir, true);
Console.WriteLine(failed == 0 ? "all checks passed" : failed + " failed");
return failed == 0 ? 0 : 1;
