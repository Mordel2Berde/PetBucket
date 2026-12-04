using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace PetBucket
{
	/// <summary>
	/// Attraction: hungry tamed creatures, and tamed young ones, follow a player whose bucket holds a food they like.
	///
	/// A creature is simulated by its owner, who may not be the player carrying the bucket. So each
	/// player publishes in their own ZDO the hash of the food they lure with (0 when none): bucket
	/// equipped, a food selected and at least one in the inventory. The owner of the creature reads
	/// that value for every nearby player.
	///
	/// A creature notices a bucket within NoticeRange and, once attracted, keeps following within
	/// FollowRange. Once fed (no longer hungry) it stops following: drop the food where you want it
	/// to stay. A creature told to stay keeps its new place: its patrol point follows it.
	/// </summary>
	internal static class Lure
	{
		private static readonly int LureKey = "PetBucket_lure".GetStableHashCode();

		private static readonly AccessTools.FieldRef<Character, ZNetView> NViewOf =
			AccessTools.FieldRefAccess<Character, ZNetView>("m_nview");
		private static readonly AccessTools.FieldRef<BaseAI, Character> CharacterOf =
			AccessTools.FieldRefAccess<BaseAI, Character>("m_character");
		private static readonly AccessTools.FieldRef<BaseAI, bool> PatrolOf =
			AccessTools.FieldRefAccess<BaseAI, bool>("m_patrol");
		private static readonly AccessTools.FieldRef<BaseAI, Vector3> PatrolPointOf =
			AccessTools.FieldRefAccess<BaseAI, Vector3>("m_patrolPoint");
		private static readonly Action<BaseAI, GameObject, float> FollowCall =
			AccessTools.MethodDelegate<Action<BaseAI, GameObject, float>>(AccessTools.Method(typeof(BaseAI), "Follow"));

		private sealed class State
		{
			public Player? Lurer;
			public bool Resolved;
			public Tameable? Tameable;
			/// <summary>Foods it likes: its own, or for a young one without any, those of the adult.</summary>
			public List<ItemDrop>? Foods;
		}

		private static readonly ConditionalWeakTable<BaseAI, State> States = new ConditionalWeakTable<BaseAI, State>();

		// ---------------------------------------------------------------- player side

		private static float _nextPublish;

		/// <summary>Publishes the food the local player lures with, a few times per second.</summary>
		public static void Publish(Player player)
		{
			if (Time.time < _nextPublish)
				return;
			_nextPublish = Time.time + 0.2f;
			ZNetView nview = NViewOf(player);
			if (nview == null || !nview.IsValid() || !nview.IsOwner())
				return;
			int hash = LuringFood(player);
			ZDO zdo = nview.GetZDO();
			if (zdo.GetInt(LureKey) != hash)
				zdo.Set(LureKey, hash);
		}

		private static int LuringFood(Player player)
		{
			if (player.IsDead() || !Feed.HasBucketEquipped(player))
				return 0;
			string? selected = Feed.GetSelected(player);
			if (selected == null || ObjectDB.instance == null)
				return 0;
			GameObject prefab = ObjectDB.instance.GetItemPrefab(selected);
			ItemDrop? drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
			if (drop == null || player.GetInventory().CountItems(drop.m_itemData.m_shared.m_name) == 0)
				return 0;
			return selected.GetStableHashCode();
		}

		// ---------------------------------------------------------------- creature side

		/// <summary>Replaces idle roaming by following the lurer, if there is one.</summary>
		public static bool TryFollow(BaseAI baseAI, float dt)
		{
			Character c = CharacterOf(baseAI);
			State state = States.GetOrCreateValue(baseAI);
			if (!IsLurable(c, baseAI, state))
			{
				state.Lurer = null;
				return false;
			}
			state.Lurer = FindLurer(c, state.Foods!, state.Lurer);
			if (state.Lurer == null)
				return false;

			FollowCall(baseAI, state.Lurer.gameObject, dt);
			// A creature told to stay keeps its new place.
			if (PatrolOf(baseAI) && Vector3.Distance(PatrolPointOf(baseAI), c.transform.position) > 2f)
				baseAI.SetPatrolPoint();
			return true;
		}

		private static bool IsLurable(Character c, BaseAI ai, State state)
		{
			if (c == null || !c.IsTamed() || c.HaveRider() || (ai is MonsterAI monster && monster.GetFollowTarget() != null))
				return false;
			if (!state.Resolved)
			{
				state.Resolved = true;
				state.Tameable = c.GetComponent<Tameable>();
				state.Foods = FoodsOf(ai);
			}
			if (state.Foods == null || state.Foods.Count == 0)
				return false;
			// Young ones (cub, piglet, calf, chick, hatchling) have no Tameable, so no hunger:
			// they always follow the bucket, like they follow their mother.
			return state.Tameable == null ? c.GetComponent<Growup>() != null : state.Tameable.IsHungry();
		}

		/// <summary>
		/// The creature's own foods, or for a young one that has none, the foods of the adult it
		/// grows into (all of them when it may become several creatures).
		/// </summary>
		private static List<ItemDrop>? FoodsOf(BaseAI ai)
		{
			// Young wolves, boars, loxes and chickens use AnimalAI, which has no food list.
			if (ai is MonsterAI monster && monster.m_consumeItems != null && monster.m_consumeItems.Count > 0)
				return monster.m_consumeItems;
			Growup? growup = ai.GetComponent<Growup>();
			if (growup == null)
				return null;
			var foods = new List<ItemDrop>();
			AddFoods(growup.m_grownPrefab, foods);
			if (growup.m_altGrownPrefabs != null)
				foreach (Growup.GrownEntry entry in growup.m_altGrownPrefabs)
					AddFoods(entry.m_prefab, foods);
			return foods;
		}

		private static void AddFoods(GameObject? adult, List<ItemDrop> foods)
		{
			MonsterAI? ai = adult != null ? adult.GetComponent<MonsterAI>() : null;
			if (ai?.m_consumeItems == null)
				return;
			foreach (ItemDrop food in ai.m_consumeItems)
				if (food != null && !foods.Contains(food))
					foods.Add(food);
		}

		private static Player? FindLurer(Character c, List<ItemDrop> foods, Player? current)
		{
			Vector3 pos = c.transform.position;
			float keep = Mathf.Max(Plugin.NoticeRange.Value, Plugin.FollowRange.Value);
			if (current != null && Likes(foods, LureOf(current)) && Vector3.Distance(current.transform.position, pos) <= keep)
				return current;

			Player? best = null;
			float bestDistance = Plugin.NoticeRange.Value;
			foreach (Player player in Player.GetAllPlayers())
			{
				if (player == null)
					continue;
				float d = Vector3.Distance(player.transform.position, pos);
				if (d <= bestDistance && Likes(foods, LureOf(player)))
				{
					best = player;
					bestDistance = d;
				}
			}
			return best;
		}

		internal static int LureOf(Player player)
		{
			ZNetView nview = NViewOf(player);
			return nview != null && nview.IsValid() ? nview.GetZDO().GetInt(LureKey) : 0;
		}

		private static bool Likes(List<ItemDrop> foods, int foodHash)
		{
			if (foodHash == 0)
				return false;
			foreach (ItemDrop food in foods)
				if (food != null && food.gameObject.name.GetStableHashCode() == foodHash)
					return true;
			return false;
		}
	}

	/// <summary>
	/// IdleMovement is only reached when the creature has no target, nothing to flee, no food to
	/// eat on the ground and no follow order: the right place to make it follow the bucket instead.
	/// </summary>
	[HarmonyPatch(typeof(BaseAI), "IdleMovement")]
	internal static class LureFollowPatch
	{
		private static bool Prefix(BaseAI __instance, float dt)
			=> !Lure.TryFollow(__instance, dt);
	}
}
