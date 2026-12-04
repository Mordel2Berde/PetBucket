# PetBucket

Fill a bucket with what your animals love, walk away, and let their stomachs do the rest!

PetBucket adds a **feed bucket**, held in the left hand, that lures your hungry tamed animals and
their offspring. It only affects **tamed creatures**.

## How to use

1. Craft the feed bucket at a workbench (4 wood, 2 leather scraps) and equip it.
2. In the inventory, **right click** an animal food to fill the bucket with it. The food appears in
   the bucket.
3. Walk close to your animals: those who like that food follow you.
4. You can also **left click** to throw one piece of food on the ground to feed your animals.

Food is only used up when you throw it. While the bucket is equipped, right clicking an animal food
selects it instead of eating it.

## Who follows?

- **Adults** follow when they are hungry, and stop once fed.
- **Young ones** are never hungry, so they always follow the food of their parents.
- An animal already following a player, or being ridden, ignores the bucket.

| Animal | Food |
|---|---|
| Boar | Carrot, turnip, onion, mushroom, raspberries, blueberries |
| Wolf | Raw meat, deer meat, lox meat, chicken meat, neck tail, raw fish, sausages |
| Lox | Cloudberries, barley, flax |
| Hen | Dandelion, barley, and beech, birch, carrot, onion and turnip seeds |
| Asksvin | Vineberries, fiddlehead, smoke puff |
| Moose | Lingonberries |

The list is read from the game, so tameable creatures added by other mods work too.

## Configuration

File: `BepInEx/config/Mordel2Berde.PetBucket.cfg`, or any in-game config manager. Changes
made in the file apply the next time the game starts.

In multiplayer, **the server's configuration is imposed on every player**. Only admins can change it
while playing, with a config manager.

| Section | Setting | Default | Description |
|---|---|---|---|
| Attraction | NoticeRange | 5 | Distance within which animals notice the bucket, in meters. |
| Attraction | FollowRange | 20 | Once attracted, an animal keeps following within this distance, in meters. |
| Throw | Speed | 6 | Speed of a thrown piece of food, in m/s. |
| Throw | Angle | 25 | Angle of the throw above the horizontal, in degrees. |
| Throw | Stamina | 2 | Stamina used by a throw. |
| Visual | BucketScale | 0.4 | Size of the bucket compared to the building piece. |
| Visual | HandleLength | 0.05 | Distance between the hand and the rim of the bucket, in meters. |
| Visual | HandleRotation | 120 | Rotation of the bucket around its vertical axis, in degrees. |
| Visual | Pose | Unarmed | Arm pose while holding the bucket. |

The `Visual` settings apply the next time the bucket is equipped.

Each food also has its own `Food <name>` section, created when a world is first loaded, to adjust how
it looks in the bucket: `Count`, `Scale`, `Height`, `RotationX`, `RotationY`, `RotationZ`. If you use
mods that add other animal foods, you will have to adjust their settings yourself.

## Multiplayer

The mod must be installed on the server and by every player.
