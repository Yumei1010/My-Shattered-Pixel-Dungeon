package com.myshatteredpixeldungeon.reference;

import com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster;
import com.watabou.noosa.Game;

import java.nio.file.Path;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

/**
 * FOV group reference fixtures (FOV-01, FOV-02, and the stale-output half of FOV-03).
 *
 * Executes the verbatim upstream ShadowCaster and records the complete visible bitmap plus the
 * input blocking map. No shadow-casting, rounding table, or octant logic is reimplemented here.
 */
final class FovReferenceSuite {

	private static final String GROUP = "fov";
	private static final String ENTRY_ARGS = "--group fov";
	private static final String SYMBOLS = String.join("; ",
			"com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster.castShadow(int,int,int,boolean[],boolean[],int)",
			"com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster.MAX_DISTANCE",
			"com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster.rounding");

	private static final int SIZE = 41;
	private static final int SOURCE_X = 20;
	private static final int SOURCE_Y = 20;
	private static final int SOURCE_CELL = SOURCE_X + SOURCE_Y * SIZE;

	private final List<Object> cases = new ArrayList<>();
	private final Map<String, Object> maps = new LinkedHashMap<>();
	private final RawLog raw = new RawLog(GROUP);

	private FovReferenceSuite() {
	}

	static void generate(Path outputDir) throws Exception {
		new FovReferenceSuite().run(outputDir);
	}

	private void run(Path outputDir) throws Exception {
		raw.note("sourceKind jvm-executed: bitmaps come from verbatim upstream ShadowCaster.castShadow.");
		raw.note("Every case uses a fresh boolean[] for the visible field unless the case explicitly reuses an old array.");
		raw.note("Bitmap legend: 'o' = visible true, '.' = visible false; map rows: '#' = blocking true, '.' = blocking false.");

		ReferenceGrid open = ReferenceGrid.of(openMap());
		ReferenceGrid singleWall = ReferenceGrid.of(withWalls(21, 20));
		ReferenceGrid lCorner = ReferenceGrid.of(withWalls(22, 20, 22, 21, 21, 21));
		ReferenceGrid corridor = ReferenceGrid.of(corridorMap());
		ReferenceGrid continuousWall = ReferenceGrid.of(continuousWallMap());
		ReferenceGrid mirrorLeftGrid = ReferenceGrid.of(withWalls(23, 20, 22, 19, 22, 21, 24, 18));
		ReferenceGrid mirrorRightGrid = ReferenceGrid.of(withWalls(17, 20, 18, 19, 18, 21, 16, 18));
		ReferenceGrid mirrorUpGrid = ReferenceGrid.of(withWalls(23, 20, 22, 21, 22, 19, 24, 22));

		boolean[] openAt20 = cast("fov.open-d20", open, 20, null, null);
		cast("fov.open-d0", open, 0, null, null);
		cast("fov.open-d1", open, 1, null, null);
		cast("fov.open-d2", open, 2, null, null);
		cast("fov.open-d21-clamped", open, 21, null, openAt20);

		cast("fov.single-wall-d2", singleWall, 2, null, null);
		cast("fov.single-wall-d20", singleWall, 20, null, null);
		cast("fov.l-corner-d20", lCorner, 20, null, null);
		cast("fov.corridor-d20", corridor, 20, null, null);
		cast("fov.continuous-wall-d20", continuousWall, 20, null, null);

		boolean[] mirrorLeft = cast("fov.mirror-x-left-d20", mirrorLeftGrid, 20, null, null);
		boolean[] mirrorRight = cast("fov.mirror-x-right-d20", mirrorRightGrid, 20, null, null);
		boolean[] mirrorUp = cast("fov.mirror-y-up-d20", mirrorUpGrid, 20, null, null);

		// FOV-03 / reuse: prefill the output with stale true values before the call.
		boolean[] reused = new boolean[SIZE * SIZE];
		Arrays.fill(reused, true);
		cast("fov.reuse-clears-d20", open, 20, reused, openAt20);

		boolean mirrorXHolds = mirrorEquals(mirrorLeft, mirrorRight, true);
		boolean mirrorYHolds = mirrorEquals(mirrorLeft, mirrorUp, false);
		raw.line("fov.mirror-observations",
				"leftEqualsMirrorXOfRight=" + mirrorXHolds + " ; leftEqualsMirrorYOfUp=" + mirrorYHolds);

		Map<String, Object> doc = ReferenceJsonWriter.groupHeader(GROUP);
		doc.put("entryClass", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner");
		doc.put("entryArgs", ENTRY_ARGS);
		doc.put("rawOutputFile", "raw.txt");
		doc.put("mapLegend", "'#' = blocking[cell] true; '.' = blocking[cell] false; bitmap 'o' = visible, '.' = not visible");
		doc.put("mapStorage", "All maps are " + SIZE + "x" + SIZE + " and stored once in the group-level maps table; cases reference them by mapId.");
		doc.put("programFormat", ReferenceJsonWriter.strArray(List.of(
				"Each case is exactly one ShadowCaster.castShadow call: input.api gives the signature, input.argumentOrder the parameter order.",
				"input.mapId points at the group-level map table; input.blockingArray documents how the blocking array is derived from it.",
				"input.visibleArrayBeforeCall states the initial content of the visible field (fresh all-false, or all true for the stale-output case).",
				"expected.results records that the call returns void; expected.visibleBitmap is the complete visible field afterwards.")));
		doc.put("sourceCell", cellJson());
		doc.put("maps", maps);
		doc.put("shadowCasterRounding", roundingTable());
		doc.put("roundingSensitivity", roundingSensitivity());
		doc.put("mirrorObservations", mirrorObservations(mirrorXHolds, mirrorYHolds));
		doc.put("sources", ReferenceJsonWriter.arr(
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.SHADOWCASTER_PATH, ReferenceJsonWriter.SHADOWCASTER_BLOB,
						"verbatim upstream source compiled unmodified", SYMBOLS),
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.BARRAY_PATH, ReferenceJsonWriter.BARRAY_BLOB,
						"verbatim upstream source compiled unmodified", "com.watabou.utils.BArray.setFalse(boolean[])")));
		doc.put("diagnosticAdaptations", ReferenceJsonWriter.arr(
				adaptation("tools/reference/java/stubs/com/shatteredpixel/shatteredpixeldungeon/ShatteredPixelDungeon.java",
						"ShadowCaster.castShadow() catches Exception and calls com.shatteredpixel.shatteredpixeldungeon.ShatteredPixelDungeon.reportException(Throwable); the real class pulls in the Android/libGDX application.",
						"Recorder only: forwards to the diagnostic Game recorder so a swallowed exception cannot pass silently. No FOV or gameplay logic."),
				adaptation("tools/reference/java/stubs/com/watabou/noosa/Game.java",
						"Diagnostic sink used by the ShatteredPixelDungeon stub.",
						"Recorder only; no FOV, RNG, path, or gameplay logic.")));
		doc.put("uncovered", ReferenceJsonWriter.arr(
				"Level.updateFieldOfView (S14) layering - blindness/shadow, hero visibility, grass, smoke, talents - is not covered; these fixtures only freeze ShadowCaster's visible bitmap.",
				"FOV-04 (blindness/restore, mapped vs visited) is a project-layer item and is not covered here.",
				"Roundoff: the upstream rounding table uses Math.cos/Math.asin/Math.round, which the JVM specification does not require to be bit-identical across platforms. The table is frozen in this document so drift is detected instead of silent."));
		doc.put("caseCount", cases.size());
		doc.put("cases", cases);
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("cases.json"), ReferenceJsonWriter.toPrettyJson(doc));
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("raw.txt"), raw.text());
	}

	// ---------------------------------------------------------------- casting

	private boolean[] cast(String caseId, ReferenceGrid grid, int distance, boolean[] prefill, boolean[] referenceBitmap) {
		String mapId = registerMap(grid);
		boolean[] fov = prefill != null ? prefill.clone() : new boolean[grid.width * grid.height];
		boolean[] blocking = grid.blocking();
		Game.clearReportedExceptions();
		ShadowCaster.castShadow(SOURCE_X, SOURCE_Y, grid.width, fov, blocking, distance);
		List<Throwable> reported = Game.drainReportedExceptions();
		if (!reported.isEmpty()) {
			throw new IllegalStateException("ShadowCaster reported an exception for " + caseId + ": " + reported.get(0));
		}

		int visibleCount = 0;
		int visibleWallCount = 0;
		for (int i = 0; i < fov.length; i++) {
			if (fov[i]) {
				visibleCount++;
				if (blocking[i]) {
					visibleWallCount++;
				}
			}
		}

		List<Object> bitmap = grid.render(fov, 'o', '.');
		String sha = sha256(fov);
		raw.line(caseId, "map=" + mapId + " distance=" + distance + " prefillStaleTrue=" + (prefill != null)
				+ " visibleCount=" + visibleCount + " visibleWallCells=" + visibleWallCount + " sha256=" + sha);
		for (Object row : bitmap) {
			raw.line(caseId, (String) row);
		}

		Map<String, Object> derived = ReferenceJsonWriter.obj();
		derived.put("allVisibleCellsWithinDistanceLimit", allWithinDistance(fov, grid, distance));
		derived.put("visibleCellsOutsideLimit", countOutsideDistance(fov, grid, distance));
		if (prefill != null) {
			derived.put("prefilledTrueCellsStayingTrue", countBothTrue(prefill, fov));
		}
		if (referenceBitmap != null) {
			derived.put("equalsDistance20OpenBitmap", Arrays.equals(fov, referenceBitmap));
		}

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("results", ReferenceJsonWriter.arr(
				ReferenceJsonWriter.ordered("callId", "c1", "returns", "void")));
		expected.put("visibleCount", visibleCount);
		expected.put("visibleWallCells", visibleWallCount);
		expected.put("sourceCellVisible", fov[SOURCE_CELL]);
		expected.put("visibleBitsSha256", sha);
		expected.put("visibleBitmap", bitmap);
		expected.put("derivedObservations", derived);

		Map<String, Object> input = ReferenceJsonWriter.obj();
		input.put("callId", "c1");
		input.put("api", "com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster.castShadow(int,int,int,boolean[],boolean[],int)");
		input.put("argumentOrder", "x, y, w, fieldOfView, blocking, distance");
		input.put("mapId", mapId);
		input.put("width", grid.width);
		input.put("height", grid.height);
		input.put("source", cellJson());
		input.put("distance", distance);
		input.put("visibleArrayBeforeCall", prefill == null ? "fresh all-false array" : "all cells true (stale output)");
		input.put("blockingArray", "blocking[cell] = mapRows[y].charAt(x) == '#' for the referenced map, length width*height");

		addCase(caseId, input, expected, distance);
		return fov;
	}

	private static int countBothTrue(boolean[] a, boolean[] b) {
		int n = 0;
		for (int i = 0; i < a.length; i++) {
			if (a[i] && b[i]) {
				n++;
			}
		}
		return n;
	}

	private static boolean allWithinDistance(boolean[] fov, ReferenceGrid grid, int distance) {
		return countOutsideDistance(fov, grid, distance) == 0;
	}

	private static int countOutsideDistance(boolean[] fov, ReferenceGrid grid, int distance) {
		int limit = Math.min(distance, ShadowCaster.MAX_DISTANCE);
		int outside = 0;
		for (int i = 0; i < fov.length; i++) {
			if (!fov[i]) {
				continue;
			}
			int dx = Math.abs(grid.x(i) - SOURCE_X);
			int dy = Math.abs(grid.y(i) - SOURCE_Y);
			if (Math.max(dx, dy) > limit) {
				outside++;
			}
		}
		return outside;
	}

	private static boolean mirrorEquals(boolean[] left, boolean[] right, boolean mirrorX) {
		for (int y = 0; y < SIZE; y++) {
			for (int x = 0; x < SIZE; x++) {
				int mx = mirrorX ? (2 * SOURCE_X - x) : x;
				int my = mirrorX ? y : (2 * SOURCE_Y - y);
				if (right[x + y * SIZE] != left[mx + my * SIZE]) {
					return false;
				}
			}
		}
		return true;
	}

	private static Map<String, Object> mirrorObservations(boolean xHolds, boolean yHolds) {
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("leftObstacleSetEqualsMirrorXOfRightObstacleSet", xHolds);
		m.put("leftObstacleSetEqualsMirrorYOfUpObstacleSet", yHolds);
		m.put("note", "Recorded as an observation of the executed bitmaps. A false value would document an asymmetry in the upstream octant scan instead of being silently repaired.");
		return m;
	}

	// ---------------------------------------------------------------- maps

	private String registerMap(ReferenceGrid grid) {
		for (Map.Entry<String, Object> entry : maps.entrySet()) {
			@SuppressWarnings("unchecked")
			Map<String, Object> value = (Map<String, Object>) entry.getValue();
			if (value.get("rows").equals(grid.rows())) {
				return entry.getKey();
			}
		}
		String id = "map-" + (maps.size() + 1);
		Map<String, Object> entry = ReferenceJsonWriter.obj();
		entry.put("width", grid.width);
		entry.put("height", grid.height);
		entry.put("rows", ReferenceJsonWriter.strArray(grid.rows()));
		maps.put(id, entry);
		return id;
	}

	private static String[] openMap() {
		String[] rows = new String[SIZE];
		StringBuilder edge = new StringBuilder(SIZE);
		for (int x = 0; x < SIZE; x++) {
			edge.append('#');
		}
		StringBuilder inner = new StringBuilder(SIZE);
		inner.append('#');
		for (int x = 1; x < SIZE - 1; x++) {
			inner.append('.');
		}
		inner.append('#');
		for (int y = 0; y < SIZE; y++) {
			rows[y] = (y == 0 || y == SIZE - 1) ? edge.toString() : inner.toString();
		}
		return rows;
	}

	/** Open room with the given (x,y) pairs turned into walls. */
	private static String[] withWalls(int... cells) {
		char[][] grid = toChars(openMap());
		for (int i = 0; i < cells.length; i += 2) {
			grid[cells[i + 1]][cells[i]] = '#';
		}
		return toRows(grid);
	}

	/** One-cell-wide horizontal corridor through the source row. */
	private static String[] corridorMap() {
		char[][] grid = toChars(openMap());
		for (int x = 14; x <= 26; x++) {
			grid[SOURCE_Y - 1][x] = '#';
			grid[SOURCE_Y + 1][x] = '#';
		}
		return toRows(grid);
	}

	/** Long vertical wall two columns right of the source. */
	private static String[] continuousWallMap() {
		char[][] grid = toChars(openMap());
		for (int y = 10; y <= 30; y++) {
			grid[y][SOURCE_X + 2] = '#';
		}
		return toRows(grid);
	}

	private static char[][] toChars(String[] rows) {
		char[][] grid = new char[rows.length][];
		for (int y = 0; y < rows.length; y++) {
			grid[y] = rows[y].toCharArray();
		}
		return grid;
	}

	private static String[] toRows(char[][] grid) {
		String[] rows = new String[grid.length];
		for (int y = 0; y < grid.length; y++) {
			rows[y] = new String(grid[y]);
		}
		return rows;
	}

	// ---------------------------------------------------------------- rounding table

	private static List<Object> roundingTable() {
		List<Object> rows = new ArrayList<>(ShadowCaster.MAX_DISTANCE);
		for (int i = 1; i <= ShadowCaster.MAX_DISTANCE; i++) {
			int[] values = ShadowCaster.rounding[i];
			List<Object> row = new ArrayList<>(values.length);
			for (int j = 0; j < values.length; j++) {
				row.add(values[j]);
			}
			Map<String, Object> entry = ReferenceJsonWriter.obj();
			entry.put("distance", i);
			entry.put("maxColumnPerRow", row);
			rows.add(entry);
		}
		return rows;
	}

	private static Map<String, Object> roundingSensitivity() {
		double minMargin = Double.MAX_VALUE;
		int minI = -1;
		int minJ = -1;
		for (int i = 1; i <= ShadowCaster.MAX_DISTANCE; i++) {
			for (int j = 1; j <= i; j++) {
				double x = i * Math.cos(Math.asin(j / (i + 0.5)));
				double distanceToHalf = Math.abs((x - Math.floor(x)) - 0.5);
				if (distanceToHalf < minMargin) {
					minMargin = distanceToHalf;
					minI = i;
					minJ = j;
				}
			}
		}
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("note", "Smallest distance between an i*cos(asin(j/(i+0.5))) value and a .5 rounding boundary; a tiny margin would make the frozen table platform-sensitive.");
		m.put("minDistanceToRoundingBoundary", ReferenceJsonWriter.floatValue((float) minMargin));
		m.put("atDistance", minI);
		m.put("atColumn", minJ);
		m.put("tableReadFromUpstreamStaticInitializer", true);
		return m;
	}

	private static Map<String, Object> cellJson() {
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("cell", SOURCE_CELL);
		m.put("x", SOURCE_X);
		m.put("y", SOURCE_Y);
		return m;
	}

	private static String sha256(boolean[] field) {
		try {
			MessageDigest digest = MessageDigest.getInstance("SHA-256");
			byte[] bytes = new byte[field.length];
			for (int i = 0; i < field.length; i++) {
				bytes[i] = (byte) (field[i] ? 1 : 0);
			}
			return hex(digest.digest(bytes));
		} catch (Exception e) {
			throw new IllegalStateException("SHA-256 unavailable", e);
		}
	}

	private static String hex(byte[] hash) {
		StringBuilder sb = new StringBuilder(hash.length * 2);
		for (byte b : hash) {
			sb.append(String.format(Locale.ROOT, "%02x", b));
		}
		return sb.toString();
	}

	// ---------------------------------------------------------------- case assembly

	private void addCase(String caseId, Map<String, Object> input, Map<String, Object> expected, int distance) {
		Map<String, Object> c = ReferenceJsonWriter.obj();
		c.put("caseId", caseId);
		c.put("sourceKind", "jvm-executed");
		c.put("description", "ShadowCaster.castShadow on a " + SIZE + "x" + SIZE + " walled map, distance " + distance + ".");
		c.put("upstream", ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.SHADOWCASTER_PATH,
				ReferenceJsonWriter.SHADOWCASTER_BLOB, "verbatim upstream source", SYMBOLS));
		c.put("entryPoint", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner " + ENTRY_ARGS);
		c.put("input", input);
		c.put("expected", expected);
		c.put("comparisonRule", "exact match of the complete visible bitmap (row-major booleans) and of every derived observation; visibleCount alone is not sufficient evidence");
		c.put("limitations", ReferenceJsonWriter.strArray(List.of(
				"Bitmap cells outside the queried distance must stay false; distance cropping is covered by fov.open-d20 and fov.open-d21-clamped.",
				"These fixtures freeze ShadowCaster output only; hero blindness/talent layers are not part of this group.")));
		cases.add(c);
	}

	private static Map<String, Object> adaptation(String path, String reason, String limitation) {
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("path", path);
		m.put("reason", reason);
		m.put("limitation", limitation);
		return m;
	}
}
