package com.shatteredpixel.shatteredpixeldungeon.tiles;

import com.badlogic.gdx.Preferences;
import com.shatteredpixel.shatteredpixeldungeon.Assets;
import com.shatteredpixel.shatteredpixeldungeon.Dungeon;
import com.shatteredpixel.shatteredpixeldungeon.SPDSettings;
import com.shatteredpixel.shatteredpixeldungeon.items.Heap;
import com.shatteredpixel.shatteredpixeldungeon.items.Item;
import com.shatteredpixel.shatteredpixeldungeon.items.Generator;
import com.shatteredpixel.shatteredpixeldungeon.journal.Document;
import com.shatteredpixel.shatteredpixeldungeon.levels.Level;
import com.shatteredpixel.shatteredpixeldungeon.levels.SewerLevel;
import com.shatteredpixel.shatteredpixeldungeon.levels.Terrain;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.secret.SecretRoom;
import com.shatteredpixel.shatteredpixeldungeon.levels.rooms.special.SpecialRoom;
import com.watabou.gltextures.SmartTexture;
import com.watabou.gltextures.TextureCache;
import com.watabou.noosa.Game;
import com.watabou.utils.Bundle;
import com.watabou.utils.GameSettings;
import com.watabou.utils.PathFinder;
import com.watabou.utils.Random;

import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.util.Arrays;
import java.util.HashMap;

public class TileSheetChecks {
	private static final class StaticLevel extends Level {
		StaticLevel(int width, int height, int[] cells) {
			this.width = width;
			this.height = height;
			this.length = width * height;
			this.map = Arrays.copyOf(cells, cells.length);
			PathFinder.setMapSize(width, height);
		}

		@Override
		public String tilesTex() {
			return Assets.Environment.TILES_SEWERS;
		}

		@Override
		public String waterTex() {
			return Assets.Environment.WATER_SEWERS;
		}

		@Override
		protected boolean build() {
			return true;
		}

		@Override
		protected void createMobs() {
		}

		@Override
		protected void createItems() {
		}
	}

	private static final class HeadlessSewerLevel extends SewerLevel {
		@Override
		public Heap drop(Item item, int cell) {
			Heap heap = heaps.get(cell);
			if (heap == null) {
				heap = new Heap();
				heap.pos = cell;
				heaps.put(cell, heap);
			}
			if (item != null) {
				heap.drop(item);
			}
			return heap;
		}

		@Override
		protected void createMobs() {
		}

		@Override
		protected void createItems() {
		}
	}

	@SuppressWarnings("unchecked")
	private static void installHeadlessTextures() throws Exception {
		Class<?> unsafeClass = Class.forName("sun.misc.Unsafe");
		Field theUnsafeField = unsafeClass.getDeclaredField("theUnsafe");
		theUnsafeField.setAccessible(true);
		Object unsafe = theUnsafeField.get(null);
		Method allocateInstance = unsafeClass.getMethod("allocateInstance", Class.class);
		SmartTexture stub = (SmartTexture) allocateInstance.invoke(unsafe, SmartTexture.class);
		stub.width = 256;
		stub.height = 256;

		Field allField = TextureCache.class.getDeclaredField("all");
		allField.setAccessible(true);
		HashMap<Object, SmartTexture> all = (HashMap<Object, SmartTexture>) allField.get(null);
		all.put(Assets.Environment.TILES_SEWERS, stub);
		all.put(Assets.Sprites.ITEM_ICONS, stub);
		all.put(Assets.Sprites.ITEMS, stub);
	}

	private static void initHeadlessGame() {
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

	private static String joinInts(int[] values) {
		StringBuilder sb = new StringBuilder(values.length * 3);
		for (int i = 0; i < values.length; i++) {
			if (i > 0) sb.append(',');
			sb.append(values[i]);
		}
		return sb.toString();
	}

	private static String joinBytes(byte[] values) {
		StringBuilder sb = new StringBuilder(values.length * 3);
		for (int i = 0; i < values.length; i++) {
			if (i > 0) sb.append(',');
			sb.append(values[i] & 0xFF);
		}
		return sb.toString();
	}

	private static void emitCase(String name, int depth, Level level, byte[] variance) {
		Dungeon.depth = depth;
		Dungeon.branch = 0;
		Dungeon.level = level;
		PathFinder.setMapSize(level.width(), level.height());
		DungeonTileSheet.tileVariance = Arrays.copyOf(variance, variance.length);

		DungeonTerrainTilemap terrainMap = new DungeonTerrainTilemap();
		DungeonWallsTilemap wallsMap = new DungeonWallsTilemap();

		int len = level.length();
		int[] terrain = new int[len];
		int[] flat = new int[len];
		int[] walls = new int[len];
		for (int pos = 0; pos < len; pos++) {
			int tile = level.map[pos];
			terrain[pos] = terrainMap.getTileVisual(pos, tile, false);
			flat[pos] = terrainMap.getTileVisual(pos, tile, true);
			walls[pos] = wallsMap.getTileVisual(pos, tile, false);
		}

		System.out.printf("case %s %d %d %d%n", name, depth, level.width(), level.height());
		System.out.println("map " + joinInts(level.map));
		System.out.println("var " + joinBytes(variance));
		System.out.println("terrain " + joinInts(terrain));
		System.out.println("flat " + joinInts(flat));
		System.out.println("walls " + joinInts(walls));
	}

	private static void set(int[] map, int w, int x, int y, int t) {
		map[y * w + x] = t;
	}

	private static void emitStaticSewerTopology() {
		int w = 18;
		int h = 18;
		int[] map = new int[w * h];
		Arrays.fill(map, Terrain.EMPTY);
		for (int x = 0; x < w; x++) {
			set(map, w, x, 0, Terrain.WALL);
			set(map, w, x, h - 1, Terrain.WALL);
		}
		for (int y = 0; y < h; y++) {
			set(map, w, 0, y, Terrain.WALL);
			set(map, w, w - 1, y, Terrain.WALL);
		}

		// Border & pos==mapWidth chasm edge cases
		set(map, w, 0, 1, Terrain.CHASM);
		set(map, w, 1, 0, Terrain.EMPTY);
		set(map, w, 1, 1, Terrain.DOOR); // above is border (1,0) -> !insideMap(1,0) door overhang guard

		// Row 2: WALL north of every overhang-producing terrain in row 3
		int[] southOfWall = new int[]{
			Terrain.HIGH_GRASS, Terrain.FURROWED_GRASS, Terrain.STATUE, Terrain.STATUE_SP,
			Terrain.REGION_DECO, Terrain.REGION_DECO_ALT, Terrain.ALCHEMY, Terrain.BARRICADE,
			Terrain.DOOR, Terrain.OPEN_DOOR, Terrain.LOCKED_DOOR, Terrain.HERO_LKD_DR,
			Terrain.CRYSTAL_DOOR, Terrain.EMPTY, Terrain.BOOKSHELF
		};
		for (int i = 0; i < southOfWall.length; i++) {
			set(map, w, 2 + i, 2, Terrain.WALL);
			set(map, w, 2 + i, 3, southOfWall[i]);
		}

		// Row 5: LOCKED_EXIT / UNLOCKED_EXIT north of EMPTY (EXIT_UNDERHANG) and north of WALL (internal wall)
		set(map, w, 2, 5, Terrain.LOCKED_EXIT);
		set(map, w, 3, 5, Terrain.UNLOCKED_EXIT);
		set(map, w, 5, 5, Terrain.LOCKED_EXIT);
		set(map, w, 5, 6, Terrain.WALL);
		set(map, w, 6, 5, Terrain.UNLOCKED_EXIT);
		set(map, w, 6, 6, Terrain.WALL);

		// Bookshelf & WallDeco & SecretDoor cluster
		set(map, w, 8, 5, Terrain.BOOKSHELF);
		set(map, w, 9, 5, Terrain.BOOKSHELF);
		set(map, w, 9, 6, Terrain.BOOKSHELF);
		set(map, w, 10, 5, Terrain.WALL_DECO);
		set(map, w, 11, 5, Terrain.SECRET_DOOR);
		set(map, w, 12, 5, Terrain.WALL);

		// Horizontal doors (WALL left & right, EMPTY above & below) on row 8
		int[] doors = new int[]{
			Terrain.DOOR, Terrain.OPEN_DOOR, Terrain.LOCKED_DOOR, Terrain.HERO_LKD_DR, Terrain.CRYSTAL_DOOR
		};
		for (int i = 0; i < doors.length; i++) {
			int x = 2 + i * 3;
			set(map, w, x - 1, 8, Terrain.WALL);
			set(map, w, x, 8, doors[i]);
			set(map, w, x + 1, 8, Terrain.WALL);
		}

		// Vertical doors (WALL above & below, EMPTY left & right) on row 10..12
		for (int i = 0; i < doors.length; i++) {
			int x = 2 + i * 3;
			set(map, w, x, 10, Terrain.WALL);
			set(map, w, x, 11, doors[i]);
			set(map, w, x, 12, Terrain.WALL);
		}

		// Direct visuals & water stitching & chasm stitching on rows 13..16
		int[] aboveChasm = new int[]{
			Terrain.EMPTY, Terrain.EMPTY_SP, Terrain.STATUE_SP, Terrain.REGION_DECO_ALT,
			Terrain.WALL, Terrain.HERO_LKD_DR, Terrain.WATER, Terrain.BOOKSHELF,
			Terrain.CHASM, Terrain.ENTRANCE, Terrain.EXIT, Terrain.LOCKED_EXIT,
			Terrain.ALCHEMY, Terrain.CRYSTAL_DOOR, Terrain.CUSTOM_DECO_WTR, Terrain.PEDESTAL
		};
		for (int i = 0; i < aboveChasm.length; i++) {
			set(map, w, 1 + i, 13, aboveChasm[i]);
			set(map, w, 1 + i, 14, Terrain.CHASM);
		}

		// Water stitching strip + direct ground visuals on rows 15..16
		set(map, w, 2, 15, Terrain.WATER);
		set(map, w, 3, 15, Terrain.WATER);
		set(map, w, 4, 15, Terrain.WATER);
		set(map, w, 3, 16, Terrain.WATER);
		set(map, w, 5, 15, Terrain.CUSTOM_DECO_WTR);
		set(map, w, 6, 15, Terrain.ENTRANCE);
		set(map, w, 7, 15, Terrain.ENTRANCE_SP);
		set(map, w, 8, 15, Terrain.EXIT);
		set(map, w, 9, 15, Terrain.WELL);
		set(map, w, 10, 15, Terrain.EMPTY_WELL);
		set(map, w, 11, 15, Terrain.GRASS);
		set(map, w, 12, 15, Terrain.EMBERS);
		set(map, w, 13, 15, Terrain.EMPTY_DECO);
		set(map, w, 14, 15, Terrain.SECRET_TRAP);
		set(map, w, 15, 15, Terrain.TRAP);
		set(map, w, 16, 15, Terrain.INACTIVE_TRAP);
		set(map, w, 6, 16, Terrain.CUSTOM_DECO);
		set(map, w, 7, 16, Terrain.CUSTOM_DECO_EMPTY);
		set(map, w, 8, 16, Terrain.GRASS);
		set(map, w, 9, 16, Terrain.EMBERS);
		set(map, w, 10, 16, Terrain.EMPTY_SP);
		set(map, w, 11, 16, Terrain.EMPTY_DECO);
		set(map, w, 12, 16, Terrain.HIGH_GRASS);
		set(map, w, 13, 16, Terrain.FURROWED_GRASS);

		// Deterministic variance hitting every alt threshold: 0, 4, 5, 49, 50, 52, 53, 99
		byte[] thresholds = new byte[]{0, 4, 5, 49, 50, 52, 53, 99};
		byte[] variance = new byte[w * h];
		for (int i = 0; i < variance.length; i++) {
			variance[i] = thresholds[i % thresholds.length];
		}

		emitCase("static_sewer_topology", 3, new StaticLevel(w, h, map), variance);
	}

	private static void emitStaticDepthVariants() {
		int w = 8;
		int h = 4;
		int[] map = new int[w * h];
		Arrays.fill(map, Terrain.WALL);
		for (int x = 1; x <= 6; x++) {
			set(map, w, x, 1, Terrain.REGION_DECO_ALT);
			set(map, w, x, 2, Terrain.CHASM);
		}
		set(map, w, 5, 1, Terrain.WATER);
		set(map, w, 6, 1, Terrain.REGION_DECO_ALT);
		byte[] variance = new byte[w * h];
		Arrays.fill(variance, (byte) 60);

		emitCase("static_region_deco_alt_d3", 3, new StaticLevel(w, h, map), variance);
		emitCase("static_region_deco_alt_d8", 8, new StaticLevel(w, h, map), variance);
		emitCase("static_region_deco_alt_d21", 21, new StaticLevel(w, h, map), variance);
	}

	private static void emitGeneratedSewerFloor(String name, int depth, long seed) {
		Random.pushGenerator(0L);
		Generator.fullReset();
		SpecialRoom.initForRun();
		SecretRoom.initForRun();
		Random.popGenerator();

		Dungeon.depth = depth;
		Dungeon.branch = 0;
		Dungeon.challenges = 0;
		Dungeon.seed = seed;
		Random.pushGenerator(seed);
		HeadlessSewerLevel level = new HeadlessSewerLevel();
		Dungeon.level = level;
		level.create();
		Random.popGenerator();

		DungeonTileSheet.setupVariance(level.length(), seed + depth * 31L);
		emitCase(name, depth, level, DungeonTileSheet.tileVariance);
	}

	public static void main(String[] args) throws Exception {
		initHeadlessGame();
		installHeadlessTextures();
		emitStaticSewerTopology();
		emitStaticDepthVariants();
		emitGeneratedSewerFloor("sewer_d1_s0", 1, 0L);
		emitGeneratedSewerFloor("sewer_d3_s4", 3, 4L);
		emitGeneratedSewerFloor("sewer_d4_s11", 4, 11L);
	}
}
