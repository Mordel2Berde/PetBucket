using BepInEx;
using BepInEx.Configuration;
using Jotunn.Managers;
using Jotunn.Utils;

namespace PetBucket
{
	[BepInPlugin(PluginGUID, PluginName, PluginVersion)]
	[BepInDependency(Jotunn.Main.ModGuid)]
	[NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
	public class Plugin : BaseUnityPlugin
	{
		public const string PluginGUID    = "Mordel2Berde.PetBucket";
		public const string PluginName    = "PetBucket";
		public const string PluginVersion = "1.0.0";

		internal static new BepInEx.Logging.ManualLogSource Logger = null!;
		internal static ConfigFile Cfg = null!;

		internal static ConfigEntry<float> BucketScale = null!;
		internal static ConfigEntry<float> HandleLength = null!;
		internal static ConfigEntry<ItemDrop.ItemData.AnimationState> Pose = null!;
		internal static ConfigEntry<float> HandleRotation = null!;
		internal static ConfigEntry<float> NoticeRange = null!;
		internal static ConfigEntry<float> FollowRange = null!;
		internal static ConfigEntry<float> ThrowSpeed = null!;
		internal static ConfigEntry<float> ThrowAngle = null!;
		internal static ConfigEntry<float> ThrowStamina = null!;

		private void Awake()
		{
			Logger = base.Logger;
			Cfg = Config;

			BucketScale = Config.Bind("Visual", "BucketScale", 0.4f,
				Synced("Size of the held bucket compared to the building piece.",
					new AcceptableValueRange<float>(0.1f, 1f)));
			HandleLength = Config.Bind("Visual", "HandleLength", 0.05f,
				Synced("Distance between the hand and the rim of the bucket, in meters.",
					new AcceptableValueRange<float>(0f, 0.5f)));
			HandleRotation = Config.Bind("Visual", "HandleRotation", 120f,
				Synced("Rotation of the held bucket around its vertical axis, in degrees, to put the handle in the hand.",
					new AcceptableValueRange<float>(-180f, 180f)));
			HandleRotation.SettingChanged += (_, _) => Bucket.ApplyLayout();
			Pose = Config.Bind("Visual", "Pose", ItemDrop.ItemData.AnimationState.Unarmed,
				Synced("Arm pose while holding the bucket. Applies the next time the bucket is equipped."));
			Pose.SettingChanged += (_, _) => Bucket.ApplyPose();
			NoticeRange = Config.Bind("Attraction", "NoticeRange", 5f,
				Synced("Distance within which hungry tamed creatures notice the bucket, in meters.",
					new AcceptableValueRange<float>(2f, 60f)));
			FollowRange = Config.Bind("Attraction", "FollowRange", 20f,
				Synced("Once attracted, a creature keeps following within this distance, in meters.",
					new AcceptableValueRange<float>(2f, 60f)));
			ThrowSpeed = Config.Bind("Throw", "Speed", 6f,
				Synced("Speed of a thrown piece of food, in meters per second.",
					new AcceptableValueRange<float>(0f, 20f)));
			ThrowAngle = Config.Bind("Throw", "Angle", 25f,
				Synced("Angle of the throw above the horizontal, in degrees.",
					new AcceptableValueRange<float>(-30f, 80f)));
			ThrowStamina = Config.Bind("Throw", "Stamina", 2f,
				Synced("Stamina used by a throw.", new AcceptableValueRange<float>(0f, 20f)));
			ThrowStamina.SettingChanged += (_, _) => Bucket.ApplyStamina();
			// Applies to the next equip: the prefab is updated, the item in hand is not.
			BucketScale.SettingChanged += (_, _) => Bucket.ApplyLayout();
			HandleLength.SettingChanged += (_, _) => Bucket.ApplyLayout();

			// Before joining any server: see FoodLooks.RegisterSaved.
			FoodLooks.RegisterSaved();

			AddTranslations();
			PrefabManager.OnVanillaPrefabsAvailable += Bucket.Create;
			// Fired by ZNetScene.Awake, once every creature (modded ones too) is registered.
			PrefabManager.OnPrefabsRegistered += Feed.Init;
			_harmony.PatchAll(typeof(Plugin).Assembly);
		}

		/// <summary>Description of a setting imposed by the server on every player (Jotunn "admin only" settings).</summary>
		internal static ConfigDescription Synced(string description, AcceptableValueBase? range = null)
			=> new ConfigDescription(description, range, new ConfigurationManagerAttributes { IsAdminOnly = true });

		private void Update()
		{
			if (Player.m_localPlayer != null)
				Lure.Publish(Player.m_localPlayer);
		}

		private void OnDestroy()
		{
			PrefabManager.OnPrefabsRegistered -= Feed.Init;
			_harmony.UnpatchSelf();
		}

		private readonly HarmonyLib.Harmony _harmony = new HarmonyLib.Harmony(PluginGUID);

		private static void AddTranslations()
		{
			var loc = LocalizationManager.Instance.GetLocalization();
			loc.AddTranslation("English", new System.Collections.Generic.Dictionary<string, string>
			{
				{ "item_petbucket", "Feed bucket" },
				{ "item_petbucket_description", "A small bucket of feed to lead your tamed animals." },
				{ "msg_petbucket_feed", "Bucket filled with:" },
				{ "msg_petbucket_empty", "No food selected (right click a food in the inventory)" },
			});
			loc.AddTranslation("French", new System.Collections.Generic.Dictionary<string, string>
			{
				{ "item_petbucket", "Seau de nourriture" },
				{ "item_petbucket_description", "Un petit seau de nourriture pour mener vos animaux apprivoisés." },
				{ "msg_petbucket_feed", "Seau rempli de :" },
				{ "msg_petbucket_empty", "Aucune denrée choisie (clic droit sur une denrée dans l'inventaire)" },
			});
		}
	}
}
