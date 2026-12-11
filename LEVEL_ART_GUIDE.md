# Swapping in real art

Most of the level is built by code when you press Play. The **Asset Library** lets you replace any part of it with your own models. Empty slots fall back to the code-built version, so the game always runs.

Open it with **Tools > Level > Open Asset Library**.

## Before you edit any prefab: turn off Auto Save

Every time you open a prefab (double-click it), look at the **top right of the Scene view** and **untick Auto Save**. With it on, Unity re-saves the whole prefab after every tiny change, and big level prefabs freeze Unity for seconds each time.

- Save with **Ctrl+S** (Cmd+S on Mac) when you're done, or click **Save** at the top right of the Scene view.
- When you leave the prefab, Unity asks to save if you forgot. Click **Save**.
- The setting is remembered on your computer, but check it each time you work on a new computer.

## Slots

| Slot key | Replaces | Where your model goes |
|---|---|---|
| `House` | the outside of every Whoville house | the builder places it |
| `House_<Name>` (e.g. `House_Luke`) | one person's house | the builder places it |
| `Snowman` | the snowman at the start | the builder places it |
| `Santa` | Santa's body | follows Santa |
| `Area.Whoville` | the whole town | exactly where you built it |
| `Area.Mountain` | the climb, pines, cave and cave decor | exactly where you built it |
| `Area.World` | far ground, hills, forest, sky dome | exactly where you built it |
| `Area.SpawnArea` | trees, lamps, gifts, campfire at the start | exactly where you built it |

## Replacing one object (house, snowman, Santa)

1. Model it facing **+Z** (the blue arrow) with the pivot at the **bottom center**.
   - House: about 6 units wide, door opening on the +Z side about 1.7 wide and 2.3 tall. The inside, bed and sleeping Who are still added by code, and the old walls stay as invisible colliders.
   - Santa: about 3 units tall, feet at 0. An Animator with a float called `Speed` gets his walking speed.
2. Make a prefab (untick **Auto Save** when you open it to edit), add a slot with the key, drag the prefab in. Use the slot's **Scale** and **Y Rotation** if it comes in wrong.

## Replacing a whole area (town, mountain, world)

**Fastest start: save the current code-built area and edit it.**

1. Press **Play**, wait a few seconds.
2. **Tools > Level > Save Generated Area >** pick the area.
3. Click **Yes, use it**. It's saved in `Assets/LevelArt/<Area>/` and put in its slot.
4. Stop Play. Open the prefab, **untick Auto Save** (top right of the Scene view), and replace, move or delete pieces with your own models. Press **Ctrl+S** to save.

The area is saved as small **part prefabs** in `Assets/LevelArt/<Area>/Parts/` (one per house, the plaza, the pines, the terrain...). The area prefab just places them.

- **Changing one house or piece:** open its prefab in `Parts`. It's small, so saving is fast, and two people can work on different parts without git conflicts.
- **Moving pieces around:** open the area prefab.
- **Still slow?** Make sure **Auto Save** is unticked, and that you're editing the small part prefab, not the house inside the big area prefab.
- **Saved an area before parts existed?** Click its prefab in the Project window, then **Tools > Level > Split Selected Area Prefab Into Parts**.

Or build your own from scratch: build it in the scene **in the right spot**, drag it into a prefab, put the prefab in the slot, and delete it from the scene.

### Level Markers: make sure the game still works

Add **Add Component > Level Marker** for the parts the game needs:

| Role | Use it for |
|---|---|
| **Ground** | Put it ON your terrain/floor/road. Makes it walkable and sled-able. |
| **SleepingWho** | An empty object on each bed, facing the door. This is where Santa delivers presents. Type the Who's name in Target Name. Optional children: `GiftSpot` (where the gift appears) and a TextMeshPro (the "Z z z"). |
| **MoveSceneObject** | Moves a scene object here: `InsideSpawn`, `OutsideSpawn`, `EntranceDoor`, `ExitDoor`, `Grinch`, `UpPoint1`–`UpPoint4` (sled road). The saved mountain already has these. |
| **HideSceneObject** | Hides a scene object, e.g. the grey `Whoville` platform. Tick **Keep Collider** to still walk on it. |

Markers show as colored circles in the Scene view (green ground, yellow Who, blue move, red hide).

**Need enough Whos:** the game needs at least as many SleepingWho markers as presents (currently 5).

## Team rules

- Untick **Auto Save** whenever you open a prefab, and save with Ctrl+S.
- Only one person edits `SampleScene` at a time. Scene files don't merge in git.
- Each person works in their own prefab. Prefabs merge much better than the scene.
- `.fbx` and `.blend` files go through Git LFS automatically.
