using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PetBucket
{
	/// <summary>
	/// Food loaded in the bucket, the bucket's "ammo".
	///
	/// While the bucket is equipped, a right click on an animal food in the inventory selects it
	/// instead of eating it. Animal foods are the <see cref="MonsterAI.m_consumeItems"/> of every
	/// tameable creature: carrots, berries, mushrooms, but also raw meat or seeds, that the player
	/// cannot eat anyway. Any other item keeps its vanilla right click.
	///
	/// The choice is a prefab name, kept in the player's custom data (saved with the character), so
	/// any stack of that food can be used.
	/// </summary>
	internal static class Feed
	{
		private const string SelectedKey = "PetBucket_feed";

		private static HashSet<string>? _foods;

		/// <summary>Prefab names eaten by at least one tameable creature. Built once, after ZNetScene loads.</summary>
		private static HashSet<string> Foods
		{
			get
			{
				if (_foods != null)
					return _foods;
				var foods = new HashSet<string>();
				if (ZNetScene.instance == null)
					return foods;
				var creatures = new List<string>();
				foreach (GameObject prefab in ZNetScene.instance.m_prefabs)
				{
					if (prefab == null)
						continue;
					Growup growup = prefab.GetComponent<Growup>();
					if (growup != null && prefab.GetComponent<BaseAI>() != null && growup.m_grownPrefab != null)
						creatures.Add($"{prefab.name} (young {prefab.GetComponent<BaseAI>().GetType().Name}) -> {growup.m_grownPrefab.name}");
					if (prefab.GetComponent<Tameable>() == null)
						continue;
					MonsterAI ai = prefab.GetComponent<MonsterAI>();
					if (ai == null || ai.m_consumeItems == null)
						continue;
					var eaten = new List<string>();
					foreach (ItemDrop food in ai.m_consumeItems)
						if (food != null)
						{
							foods.Add(food.gameObject.name);
							eaten.Add(food.gameObject.name);
						}
					creatures.Add($"{prefab.name}: {string.Join(", ", eaten)}");
				}
				Plugin.Logger.LogInfo("Tamed creatures and young ones:\n  " + string.Join("\n  ", creatures));
				_foods = foods;
				Plugin.Logger.LogInfo($"{foods.Count} animal foods: {string.Join(", ", foods)}");
				FoodLooks.Register(foods);
				return foods;
			}
		}

		/// <summary>Called once ZNetScene has registered every prefab: builds the list and the config sections.</summary>
		public static void Init()
		{
			_foods = null;
			_ = Foods;
		}

		public static bool IsFood(ItemDrop.ItemData item)
			=> item.m_dropPrefab != null && Foods.Contains(item.m_dropPrefab.name);

		public static bool HasBucketEquipped(Player player)
		{
			foreach (ItemDrop.ItemData item in player.GetInventory().GetEquippedItems())
				if (item.m_dropPrefab != null && item.m_dropPrefab.name == Bucket.PrefabName)
					return true;
			return false;
		}

		public static string? GetSelected(Player player)
			=> player.m_customData.TryGetValue(SelectedKey, out string name) ? name : null;

		public static void Select(Player player, ItemDrop.ItemData item)
		{
			player.m_customData[SelectedKey] = item.m_dropPrefab.name;
			player.Message(MessageHud.MessageType.Center, "$msg_petbucket_feed " + item.m_shared.m_name);
		}
	}

	/// <summary>Right click in the inventory: selects the food instead of eating it while the bucket is equipped.</summary>
	[HarmonyPatch(typeof(InventoryGui), "OnRightClickItem")]
	internal static class FeedSelectPatch
	{
		private static bool Prefix(InventoryGrid grid, ItemDrop.ItemData item)
		{
			Player player = Player.m_localPlayer;
			if (item == null || player == null || grid.GetInventory() != player.GetInventory())
				return true;
			if (!Feed.HasBucketEquipped(player) || !Feed.IsFood(item))
				return true;
			Feed.Select(player, item);
			return false;
		}
	}
}
