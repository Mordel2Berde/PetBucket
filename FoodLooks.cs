using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;

namespace PetBucket
{
	/// <summary>How a food looks in the bucket: one config section per animal food, created automatically.</summary>
	internal sealed class FoodLook
	{
		public ConfigEntry<int> Count = null!;
		public ConfigEntry<float> Scale = null!;
		public ConfigEntry<float> Height = null!;
		public ConfigEntry<float> RotX = null!;
		public ConfigEntry<float> RotY = null!;
		public ConfigEntry<float> RotZ = null!;
	}

	/// <summary>
	/// Creates the "Food &lt;prefab&gt;" config sections, for every food eaten by a tameable creature
	/// (modded creatures included), once the game has loaded its prefabs. When a value changes (config
	/// manager, or values received from the server), <see cref="Version"/> changes and the buckets in
	/// hand redraw their content.
	/// </summary>
	internal static class FoodLooks
	{
		private readonly struct Defaults
		{
			public readonly int Count;
			public readonly float Scale, Height, RotX, RotY, RotZ;

			public Defaults(int count, float scale, float height, float rotX, float rotY, float rotZ)
			{
				Count = count;
				Scale = scale;
				Height = height;
				RotX = rotX;
				RotY = rotY;
				RotZ = rotZ;
			}
		}

		/// <summary>Foods of other mods, whose model is unknown.</summary>
		private static readonly Defaults Unknown = new Defaults(3, 1f, -0.03f, 0f, 40f, 25f);

		/// <summary>Default look of the vanilla foods, tuned by hand: count, scale, height, rotations.</summary>
		private static readonly Dictionary<string, Defaults> Vanilla = new Dictionary<string, Defaults>
		{
			{ "Barley", new Defaults(3, 0.5f, -0.1f, 0f, 40f, 25f) },
			{ "BeechSeeds", new Defaults(3, 0.6f, -0.15f, 0f, 40f, 25f) },
			{ "BirchSeeds", new Defaults(3, 0.5f, -0.1f, -180f, -90f, 25f) },
			{ "Blueberries", new Defaults(3, 0.6f, -0.2f, 0f, 40f, 25f) },
			{ "Carrot", new Defaults(3, 0.6f, -0.18f, -80f, 40f, 25f) },
			{ "CarrotSeeds", new Defaults(3, 0.6f, -0.12f, 0f, 40f, 25f) },
			{ "ChickenMeat", new Defaults(3, 0.5f, -0.15f, 45f, 40f, 25f) },
			{ "Cloudberry", new Defaults(3, 0.7f, -0.2f, 0f, 60f, 25f) },
			{ "Dandelion", new Defaults(3, 0.45f, -0.15f, 90f, -120f, 0f) },
			{ "DeerMeat", new Defaults(3, 0.5f, -0.16f, 45f, 30f, 25f) },
			{ "Fiddleheadfern", new Defaults(3, 0.5f, -0.13f, 45f, -40f, 25f) },
			{ "FishRaw", new Defaults(3, 0.42f, -0.18f, -70f, 60f, 10f) },
			{ "Flax", new Defaults(3, 0.22f, -0.06f, 0f, 10f, 15f) },
			{ "Lingonberry", new Defaults(3, 0.75f, -0.1f, 0f, 70f, 25f) },
			{ "LoxMeat", new Defaults(3, 0.32f, -0.07f, -70f, 60f, 25f) },
			{ "Mushroom", new Defaults(3, 0.5f, -0.2f, 20f, 40f, 25f) },
			{ "MushroomSmokePuff", new Defaults(3, 0.32f, -0.21f, 0f, 10f, 25f) },
			{ "NeckTail", new Defaults(3, 0.45f, -0.06f, -70f, 80f, 25f) },
			{ "Onion", new Defaults(3, 0.43f, -0.19f, 0f, 180f, 25f) },
			{ "OnionSeeds", new Defaults(3, 0.6f, -0.11f, 0f, 90f, 25f) },
			{ "Raspberry", new Defaults(3, 0.7f, -0.2f, 0f, 40f, 25f) },
			{ "RawMeat", new Defaults(3, 0.5f, -0.2f, -70f, 40f, 25f) },
			{ "Sausages", new Defaults(3, 0.32f, -0.14f, -60f, 40f, 25f) },
			{ "Turnip", new Defaults(3, 0.33f, -0.19f, 0f, 180f, 15f) },
			{ "TurnipSeeds", new Defaults(3, 0.55f, -0.12f, 0f, 120f, 25f) },
			{ "Vineberry", new Defaults(3, 0.3f, -0.14f, 0f, 20f, 25f) },
		};

		private static readonly Dictionary<int, FoodLook> ByHash = new Dictionary<int, FoodLook>();

		/// <summary>Incremented on each change of a food setting.</summary>
		public static int Version { get; private set; }

		public static FoodLook? Get(int foodHash)
			=> ByHash.TryGetValue(foodHash, out FoodLook look) ? look : null;

		/// <summary>
		/// Creates the sections already present in the config file, at game start. On a client joining a
		/// server, Jotunn does not let synced settings read the file: created only then, they would take
		/// their default values and the player's own ones would be overwritten in the file.
		/// </summary>
		public static void RegisterSaved()
		{
			const string prefix = "[Food ";
			string path = Plugin.Cfg.ConfigFilePath;
			if (!File.Exists(path))
				return;
			Register(File.ReadAllLines(path)
				.Select(line => line.Trim())
				.Where(line => line.StartsWith(prefix) && line.EndsWith("]"))
				.Select(line => line.Substring(prefix.Length, line.Length - prefix.Length - 1))
				.ToList());
		}

		public static void Register(IEnumerable<string> foods)
		{
			ConfigFile config = Plugin.Cfg;
			bool save = config.SaveOnConfigSet;
			config.SaveOnConfigSet = false;
			int added = 0;
			foreach (string name in foods.OrderBy(n => n))
			{
				int hash = name.GetStableHashCode();
				if (ByHash.ContainsKey(hash))
					continue;
				string section = "Food " + name;
				Defaults d = Vanilla.TryGetValue(name, out Defaults known) ? known : Unknown;
				var look = new FoodLook
				{
					Count = config.Bind(section, "Count", d.Count,
						Plugin.Synced("Number of pieces shown in the bucket.", new AcceptableValueRange<int>(0, 6))),
					Scale = config.Bind(section, "Scale", d.Scale,
						Plugin.Synced("Size of each piece, 1 = real size.", new AcceptableValueRange<float>(0.05f, 3f))),
					Height = config.Bind(section, "Height", d.Height,
						Plugin.Synced("Height of the pieces relative to the rim, in meters (negative = inside).",
							new AcceptableValueRange<float>(-0.3f, 0.3f))),
					RotX = config.Bind(section, "RotationX", d.RotX,
						Plugin.Synced("Rotation of each piece around X, in degrees.", new AcceptableValueRange<float>(-180f, 180f))),
					RotY = config.Bind(section, "RotationY", d.RotY,
						Plugin.Synced("Rotation of each piece around Y (vertical), in degrees.", new AcceptableValueRange<float>(-180f, 180f))),
					RotZ = config.Bind(section, "RotationZ", d.RotZ,
						Plugin.Synced("Rotation of each piece around Z, in degrees.", new AcceptableValueRange<float>(-180f, 180f))),
				};
				look.Count.SettingChanged += (_, _) => Version++;
				look.Scale.SettingChanged += (_, _) => Version++;
				look.Height.SettingChanged += (_, _) => Version++;
				look.RotX.SettingChanged += (_, _) => Version++;
				look.RotY.SettingChanged += (_, _) => Version++;
				look.RotZ.SettingChanged += (_, _) => Version++;
				ByHash[hash] = look;
				added++;
			}
			config.SaveOnConfigSet = save;
			if (added > 0)
			{
				config.Save();
				Version++;
				Plugin.Logger.LogInfo($"{added} food sections loaded in the config.");
			}
		}
	}
}
