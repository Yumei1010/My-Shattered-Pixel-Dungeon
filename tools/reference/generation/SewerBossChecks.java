// GPL-3.0-or-later. SewerBossLevel (depth 5) parity probe for Shattered Pixel Dungeon 4.0.3 (0fbf411d).
import com.badlogic.gdx.Preferences;
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.SPDSettings;
import com.shatteredpixel.shatteredpixeldungeon.actors.mobs.Goo;
import com.shatteredpixel.shatteredpixeldungeon.actors.mobs.Mob;
import com.shatteredpixel.shatteredpixeldungeon.actors.mobs.npcs.RatKing;
import com.shatteredpixel.shatteredpixeldungeon.items.Gold;
import com.shatteredpixel.shatteredpixeldungeon.items.Heap;
import com.shatteredpixel.shatteredpixeldungeon.items.Item;
import com.shatteredpixel.shatteredpixeldungeon.journal.Document;
import com.shatteredpixel.shatteredpixeldungeon.levels.SewerBossLevel;
import com.shatteredpixel.shatteredpixeldungeon.levels.builders.Builder;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.Room;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.sewerboss.GooBossRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.standard.StandardRoom;
import com.watabou.noosa.Game;
import com.watabou.utils.Bundle;
import com.watabou.utils.GameSettings;
import com.watabou.utils.Random;

import java.lang.reflect.Proxy;
import java.util.*;

public final class SewerBossChecks {
	private static final String RADIX62 = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

	private static void initHeadless() {
		Game.version = "4.0.3";
		Game.versionCode = 845;
		Preferences prefs = (Preferences) Proxy.newProxyInstance(
			Preferences.class.getClassLoader(),
			new Class<?>[]{Preferences.class},
			(proxy, method, args) -> {
				Class<?> rt = method.getReturnType();
				if (rt == boolean.class) return args != null && args.length > 1 ? args[1] : false;
				if (rt == int.class) return args != null && args.length > 1 ? args[1] : 0;
				if (rt == long.class) return args != null && args.length > 1 ? args[1] : 0L;
				if (rt == float.class) return args != null && args.length > 1 ? args[1] : 0f;
				if (rt == String.class) return args != null && args.length > 1 ? args[1] : "";
				if (rt == Preferences.class) return proxy;
				return null;
			}
		);
		GameSettings.set(prefs);
		SPDSettings.intro(false);
		Bundle pages = new Bundle();
		pages.put(Document.GUIDE_INTRO, 2);
		pages.put(Document.GUIDE_SEARCHING, 2);
		Bundle docs = new Bundle();
		docs.put(Document.ADVENTURERS_GUIDE.name(), pages);
		Bundle root = new Bundle();
		root.put("documents", docs);
		Document.restore(root);
	}

	private static final class BossProbe extends SewerBossLevel {
		final List<Room> builtOrder = new ArrayList<>();

		@Override
		protected Builder builder() {
			final Builder inner = super.builder();
			return new Builder() {
				@Override
				public ArrayList<Room> build(ArrayList<Room> rooms) {
					ArrayList<Room> result = inner.build(rooms);
					if (result != null) {
						builtOrder.clear();
						builtOrder.addAll(result);
					}
					return result;
				}
			};
		}

		@Override
		protected ArrayList<Room> initRooms() {
			// Ensure builder is FigureEightBuilder when super.initRooms() casts ((FigureEightBuilder)builder).setLandmarkRoom(gooRoom)
			return super.initRooms();
		}

		@Override
		public Heap drop(Item item, int cell) {
			Heap heap = heaps.get(cell);
			if (heap == null) {
				heap = new Heap();
				heap.pos = cell;
				heaps.put(cell, heap);
			}
			if (item != null) heap.drop(item);
			return heap;
		}

		@Override
		protected void createMobs() {
		}

		@Override
		protected void createItems() {
		}

		List<Room> roomsView() {
			return rooms;
		}
	}

	private static String encodeRow(int[] map, int width, int y) {
		StringBuilder sb = new StringBuilder("row ");
		for (int x = 0; x < width; x++) {
			int t = map[y * width + x];
			if (t < 0 || t >= RADIX62.length()) throw new AssertionError("Unsupported terrain " + t);
			sb.append(RADIX62.charAt(t));
		}
		return sb.toString();
	}

	public static void main(String[] args) {
		initHeadless();
		Set<String> seenGoo = new TreeSet<>();
		for (long seed = 0; seed < 32; seed++) {
			Dungeon.depth = 5;
			Dungeon.branch = 0;
			Dungeon.challenges = 0;
			Dungeon.seed = seed;
			Random.pushGenerator(seed);

			var level = new SewerBossLevel() {
				@Override
				public Heap drop(Item item, int cell) {
					Heap heap = heaps.get(cell);
					if (heap == null) {
						heap = new Heap();
						heap.pos = cell;
						heaps.put(cell, heap);
					}
					if (item != null) heap.drop(item);
					return heap;
				}

				@Override
				protected void createMobs() {
				}

				@Override
				protected void createItems() {
				}

				boolean buildDirect() {
					do {
						width = height = length = 0;
						transitions = new ArrayList<>();
						mobs = new HashSet<>();
						heaps = new com.watabou.utils.SparseArray<>();
						blobs = new HashMap<>();
						plants = new com.watabou.utils.SparseArray<>();
						traps = new com.watabou.utils.SparseArray<>();
						customTiles = new ArrayList<>();
						customTerrain = new ArrayList<>();
						customWalls = new ArrayList<>();
					} while (!build());
					return true;
				}
			};
			Dungeon.level = level;
			level.buildDirect();
			long nextRng = Random.Long();
			Random.popGenerator();

			int gooPos = -1;
			int ratKingPos = -1;
			for (Mob m : level.mobs) {
				if (m instanceof Goo) gooPos = m.pos;
				else if (m instanceof RatKing) ratKingPos = m.pos;
			}
			String gooRoomName = "?";
			List<Room> roomList = level.rooms();
			for (Room r : roomList) {
				if (r instanceof GooBossRoom) {
					gooRoomName = r.getClass().getSimpleName();
					seenGoo.add(gooRoomName);
				}
			}

			System.out.printf("seed %d %s%n", seed, gooRoomName);
			System.out.printf("map %d %d %d %d%n", level.width(), level.height(), level.entrance(), level.exit());
			System.out.printf("boss %d %d%n", gooPos, ratKingPos);

			for (int i = 0; i < roomList.size(); i++) {
				Room r = roomList.get(i);
				String cat = r instanceof StandardRoom ? ((StandardRoom) r).sizeCat.name() : "NONE";
				System.out.printf("room %d %s %s %d %d %d %d%n", i, r.getClass().getSimpleName(), cat,
					r.left, r.top, r.right, r.bottom);
				for (Room n : r.connected.keySet()) {
					int j = roomList.indexOf(n);
					Room.Door d = r.connected.get(n);
					if (i < j) {
						System.out.printf("edge %d %d %d %d %s%n", i, j, d.x, d.y, d.type);
					}
				}
			}

			for (int cell = 0; cell < level.map.length; cell++) {
				Heap h = level.heaps.get(cell);
				if (h != null && h.peek() instanceof Gold g) {
					System.out.printf("gold %d %d%n", cell, g.quantity());
				}
			}

			for (int y = 0; y < level.height(); y++) {
				System.out.println(encodeRow(level.map, level.width(), y));
			}
			System.out.println("next " + nextRng);
		}
		if (seenGoo.size() != 4) {
			throw new AssertionError("Expected all 4 GooBossRoom variants, got " + seenGoo);
		}
		System.err.println("SewerBoss floors emitted: 32, goo variants: " + seenGoo);
	}
}
