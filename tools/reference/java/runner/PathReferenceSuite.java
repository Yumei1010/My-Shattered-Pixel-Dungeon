package com.myshatteredpixeldungeon.reference;

import com.watabou.utils.PathFinder;

import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

/**
 * Path-group reference fixtures (PATH-01..PATH-04 evidence).
 *
 * Executes the verbatim upstream com.watabou.utils.PathFinder on ASCII maps and records the
 * exact upstream results: full path (or null), getStep, and the resulting distance field.
 * No BFS, neighbour order, or tie-break is reimplemented here.
 */
final class PathReferenceSuite {

	private static final String GROUP = "path";
	private static final String ENTRY_ARGS = "--group path";
	private static final String SYMBOLS = String.join("; ",
			"com.watabou.utils.PathFinder.setMapSize(int,int)",
			"com.watabou.utils.PathFinder.find(int,int,boolean[])",
			"com.watabou.utils.PathFinder.getStep(int,int,boolean[])",
			"com.watabou.utils.PathFinder.distance (public static field, read only)");

	private static final String[] M7_OPEN = {
			"#######",
			"#.....#",
			"#.....#",
			"#.....#",
			"#.....#",
			"#.....#",
			"#######"
	};
	private static final String[] M7_SPLIT = {
			"#######",
			"#..#..#",
			"#..#..#",
			"#..#..#",
			"#..#..#",
			"#..#..#",
			"#######"
	};
	private static final String[] M7_PINCH = {
			"#######",
			"#.....#",
			"#..#..#",
			"#.#...#",
			"#.....#",
			"#.....#",
			"#######"
	};
	private static final String[] M7_MASK = {
			"#######",
			"#.....#",
			"#.....#",
			"#.#...#",
			"#.....#",
			"#.....#",
			"#######"
	};

	private static final String[] M9_OPEN = {
			"#########",
			"#.......#",
			"#.......#",
			"#.......#",
			"#.......#",
			"#.......#",
			"#.......#",
			"#.......#",
			"#########"
	};
	private static final String[] M9_SPLIT = {
			"#########",
			"#...#...#",
			"#...#...#",
			"#...#...#",
			"#...#...#",
			"#...#...#",
			"#...#...#",
			"#...#...#",
			"#########"
	};
	private static final String[] M9_BRANCH = {
			"#########",
			"#.......#",
			"#.......#",
			"#...#...#",
			"#...#...#",
			"#...#...#",
			"#.......#",
			"#.......#",
			"#########"
	};
	private static final String[] M9_PINCH = {
			"#########",
			"#.......#",
			"#.......#",
			"#.......#",
			"#....#..#",
			"#...#...#",
			"#.......#",
			"#.......#",
			"#########"
	};
	private static final String[] M9_MASK = {
			"#########",
			"#.......#",
			"#.......#",
			"#.......#",
			"#...#...#",
			"#.......#",
			"#.......#",
			"#.......#",
			"#########"
	};

	private final List<Object> cases = new ArrayList<>();
	private final RawLog raw = new RawLog(GROUP);

	private PathReferenceSuite() {
	}

	static void generate(Path outputDir) throws Exception {
		new PathReferenceSuite().run(outputDir);
	}

	private void run(Path outputDir) throws Exception {
		raw.note("sourceKind jvm-executed: paths, getStep and the distance field come from verbatim upstream PathFinder.");
		raw.note("Every case calls setMapSize(width,height) first; that call reallocates PathFinder.distance to all zeros (maxVal is only the fill source used inside buildDistanceMap), so a distance field left untouched by a failed build is all zeros.");
		raw.note("'path': null means the upstream find() returned no Path (from==to or unreachable); it is never converted to an empty list.");

		ReferenceGrid m7Open = ReferenceGrid.of(M7_OPEN);
		ReferenceGrid m7Split = ReferenceGrid.of(M7_SPLIT);
		ReferenceGrid m7Pinch = ReferenceGrid.of(M7_PINCH);
		ReferenceGrid m7Mask = ReferenceGrid.of(M7_MASK);
		ReferenceGrid m9Open = ReferenceGrid.of(M9_OPEN);
		ReferenceGrid m9Split = ReferenceGrid.of(M9_SPLIT);
		ReferenceGrid m9Branch = ReferenceGrid.of(M9_BRANCH);
		ReferenceGrid m9Pinch = ReferenceGrid.of(M9_PINCH);
		ReferenceGrid m9Mask = ReferenceGrid.of(M9_MASK);

		addCase("path.straight-7x7",
				"Straight corridor line across an open 7x7 room (S18).",
				m7Open, 22, 26, true,
				"Full path, getStep and the complete distance field are compared exactly.");
		addCase("path.left-edge-7x7",
				"Path along the left wall column; exercises the upstream row-start boundary trim (step % width == 0).",
				m7Open, 36, 8, true,
				"Left column 1 keeps the search off the wall ring while still hitting the x==0 boundary branch.");
		addCase("path.right-edge-7x7",
				"Path along the right wall column; exercises the upstream row-end boundary trim ((step+1) % width == 0).",
				m7Open, 12, 40, true,
				"Right column width-2 keeps the search off the wall ring while still hitting the row-end branch.");
		addCase("path.from-equals-to-7x7",
				"from == to: upstream buildDistanceMap returns false immediately, find returns null and getStep returns -1 (PATH-01).",
				m7Open, 24, 24, true,
				"Because the map is never built, PathFinder.distance is left untouched by this call. Here it is the zero-filled array just allocated by setMapSize; in a reused workspace the previous search values would remain, which path.search-reset-7x7 records.");
		addCase("path.unreachable-7x7",
				"Target is sealed behind a full-height wall column: find returns null, getStep returns -1 (PATH-01).",
				m7Split, 22, 26, true,
				"The distance field keeps the partial values of the failed search, which is recorded verbatim.");
		addCase("path.diagonal-corner-pinch-7x7",
				"Diagonal move between two orthogonally blocked cells; upstream PathFinder has no anti-corner-cut rule (PATH-03).",
				m7Pinch, 16, 24, true,
				"Expected 1-step diagonal path; a project rule that forbids corner cutting would be a registered behaviour difference, not a PathFinder result.");
		addCase("path.start-mask-false-7x7",
				"Start cell has passable[from] == false: upstream still emits a path because buildDistanceMap special-cases n == from (PATH-04).",
				m7Mask, 23, 26, false,
				"Low-level behaviour only; whether an impassable start is a legal player intent belongs to a project-contract test.");
		addCase("path.target-mask-false-7x7",
				"Target cell has passable[to] == false: upstream seeds distance[to] = 0 regardless, so a path is still produced (PATH-04).",
				m7Mask, 22, 23, false,
				"Low-level behaviour only; the project must define its own target-validity contract.");

		addCase("path.straight-9x9",
				"Straight corridor line across an open 9x9 room (S18).",
				m9Open, 37, 43, true,
				"Full path, getStep and the complete distance field are compared exactly.");
		addCase("path.equal-branches-9x9",
				"Three-cell wall stub forces two equal-length routes around it; the selected route exposes the upstream neighbour order (PATH-02).",
				m9Branch, 37, 43, true,
				"Both routes have the same length, so only the exact cell sequence (and full distance field) disproves a tie-break difference.");
		addCase("path.left-edge-9x9",
				"9x9 variant of the left boundary path.",
				m9Open, 64, 10, false,
				"Left column boundary handling at width 9.");
		addCase("path.right-edge-9x9",
				"9x9 variant of the right boundary path.",
				m9Open, 16, 70, false,
				"Right column boundary handling at width 9.");
		addCase("path.unreachable-9x9",
				"9x9 variant of the sealed-target case (PATH-01).",
				m9Split, 37, 43, true,
				"Full failed-search distance field is recorded.");
		addCase("path.diagonal-corner-pinch-9x9",
				"9x9 variant of the diagonal corner pinch (PATH-03).",
				m9Pinch, 40, 50, false,
				"A path produced through the pinch is upstream behaviour; changing it is a project decision.");
		addCase("path.from-equals-to-9x9",
				"9x9 variant of from == to (PATH-01).",
				m9Open, 40, 40, true,
				"Distance field must still be the untouched zero-filled array allocated by setMapSize.");
		addCase("path.start-mask-false-9x9",
				"9x9 variant of passable[start] == false (PATH-04).",
				m9Mask, 40, 43, false,
				"Low-level behaviour only.");
		addCase("path.target-mask-false-9x9",
				"9x9 variant of passable[target] == false (PATH-04).",
				m9Mask, 37, 40, false,
				"Low-level behaviour only.");

		addSearchResetCase(m7Open, m7Split);

		Map<String, Object> doc = ReferenceJsonWriter.groupHeader(GROUP);
		doc.put("entryClass", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner");
		doc.put("entryArgs", ENTRY_ARGS);
		doc.put("rawOutputFile", "raw.txt");
		doc.put("mapLegend", "'#' = passable[cell] false (path) / blocking[cell] true (FOV); '.' = open");
		doc.put("frozenObservations", ReferenceJsonWriter.strArray(List.of(
				"distance[from] is not the shortest step count: buildDistanceMap assigns distance[n] unconditionally for n == from, so a later-processed neighbour overwrites the value. In path.straight-7x7 distance[from] = 5 while the returned path takes 4 steps and the best neighbour distance is 3. Do not use distance[from] as a path-length check.",
				"path == null is upstream's only 'no path' representation; from == to and a genuinely unreachable target both produce null, so the caller must keep AlreadyAtTarget separate from unreachable.",
				"setMapSize() reallocates distance without filling it, while buildDistanceMap fills it from maxVal; a failed build after a previous search leaves that previous search's values in place.")));
		doc.put("sources", ReferenceJsonWriter.arr(
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.PATHFINDER_PATH, ReferenceJsonWriter.PATHFINDER_BLOB,
						"verbatim upstream source compiled unmodified", SYMBOLS),
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.BARRAY_PATH, ReferenceJsonWriter.BARRAY_BLOB,
						"verbatim upstream source compiled unmodified; used by getStepBack/queued reset paths only",
						"com.watabou.utils.BArray.setFalse(boolean[])")));
		doc.put("diagnosticAdaptations", ReferenceJsonWriter.arr());
		doc.put("uncovered", ReferenceJsonWriter.arr(
				"getStepBack, buildEscapeDistanceMap, the multi-goal buildDistanceMap and the limited-range overload are compiled but not exercised by this group; they stay open for a later task.",
				"PATH-05 (two different maps alternating) is a project-contract item and is not provable with a single static PathFinder workspace.",
				"Player-level legality (visited/mapped, occupancy, size) belongs to the project layer, not to this low-level fixture."));
		doc.put("caseCount", cases.size());
		doc.put("cases", cases);
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("cases.json"), ReferenceJsonWriter.toPrettyJson(doc));
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("raw.txt"), raw.text());
	}

	private void addCase(String caseId, String description, ReferenceGrid grid, int fromCell, int toCell,
			boolean includeDistance, String limitation) {
		PathFinder.setMapSize(grid.width, grid.height);
		boolean[] passable = grid.passable();
		PathFinder.Path path = PathFinder.find(fromCell, toCell, passable);
		int[] distanceAfterFind = PathFinder.distance.clone();
		int step = PathFinder.getStep(fromCell, toCell, passable);

		raw.line(caseId, "setMapSize(" + grid.width + "," + grid.height + ") from=" + fromCell + describe(grid, fromCell)
				+ " to=" + toCell + describe(grid, toCell));
		raw.line(caseId, "passable[from]=" + passable[fromCell] + " passable[to]=" + passable[toCell]);
		raw.line(caseId, "find -> " + pathSummary(path));
		raw.line(caseId, "getStep -> " + step);
		if (includeDistance) {
			raw.line(caseId, "distance after find -> " + distanceSummary(distanceAfterFind));
		}

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("passableAtFrom", passable[fromCell]);
		expected.put("passableAtTo", passable[toCell]);
		expected.put("found", path != null);
		expected.put("path", pathJson(path, grid));
		expected.put("getStep", grid.describe(step));
		if (includeDistance) {
			expected.put("distanceAfterFind", distanceJson(distanceAfterFind, grid));
			expected.put("distanceAfterFindSource", "com.watabou.utils.PathFinder.distance field read immediately after find()");
		}
		addCaseObject(caseId, description, grid, fromCell, toCell, expected, limitation);
	}

	private void addSearchResetCase(ReferenceGrid open, ReferenceGrid split) {
		int fromCell = 22;
		int toCell = 26;
		PathFinder.setMapSize(open.width, open.height);
		boolean[] openPassable = open.passable();
		boolean[] splitPassable = split.passable();

		PathFinder.Path first = PathFinder.find(fromCell, toCell, openPassable);
		int[] firstDistance = PathFinder.distance.clone();

		PathFinder.Path blocked = PathFinder.find(fromCell, toCell, splitPassable);
		int[] blockedDistance = PathFinder.distance.clone();

		PathFinder.Path same = PathFinder.find(24, 24, openPassable);
		int[] sameDistance = PathFinder.distance.clone();

		PathFinder.Path repeated = PathFinder.find(fromCell, toCell, openPassable);
		int[] repeatedDistance = PathFinder.distance.clone();

		String caseId = "path.search-reset-7x7";
		raw.line(caseId, "search 1 (open map, " + fromCell + "->" + toCell + ") -> " + pathSummary(first));
		raw.line(caseId, "search 2 (split map, " + fromCell + "->" + toCell + ") -> " + pathSummary(blocked));
		raw.line(caseId, "search 3 (from==to 24) -> " + pathSummary(same));
		raw.line(caseId, "search 4 (open map, " + fromCell + "->" + toCell + ") -> " + pathSummary(repeated));
		raw.line(caseId, "distances: first==repeated " + java.util.Arrays.equals(firstDistance, repeatedDistance)
				+ " ; search3-unchanged " + java.util.Arrays.equals(blockedDistance, sameDistance));

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("search1", searchJson(first, firstDistance, open, fromCell, toCell));
		expected.put("search2", searchJson(blocked, blockedDistance, split, fromCell, toCell));
		expected.put("search3", searchJson(same, sameDistance, open, 24, 24));
		expected.put("search4", searchJson(repeated, repeatedDistance, open, fromCell, toCell));
		expected.put("repeatPathEqualsFirst", String.valueOf(first).equals(String.valueOf(repeated)));
		expected.put("repeatDistanceEqualsFirst", java.util.Arrays.equals(firstDistance, repeatedDistance));
		expected.put("failedSearchKeepsWorkspaceAfterFromEqualsTo", java.util.Arrays.equals(blockedDistance, sameDistance));
		addCaseObject(caseId,
				"A reachable search, a failed search, a from==to call and a repeated search share one static workspace; no previous result may leak into the repeated search (PATH-01).",
				open, fromCell, toCell, expected,
				"The second search uses a different 7x7 map of the same size without setMapSize, which is exactly the shared-workspace condition under test.");
	}

	private Map<String, Object> searchJson(PathFinder.Path path, int[] distance, ReferenceGrid grid, int fromCell, int toCell) {
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("from", grid.describe(fromCell));
		m.put("to", grid.describe(toCell));
		m.put("found", path != null);
		m.put("path", pathJson(path, grid));
		m.put("distance", distanceJson(distance, grid));
		return m;
	}

	private void addCaseObject(String caseId, String description, ReferenceGrid grid, int fromCell, int toCell,
			Map<String, Object> expected, String limitation) {
		Map<String, Object> input = ReferenceJsonWriter.obj();
		input.put("width", grid.width);
		input.put("height", grid.height);
		input.put("mapRows", ReferenceJsonWriter.strArray(grid.rows()));
		input.put("from", grid.describe(fromCell));
		input.put("to", grid.describe(toCell));

		Map<String, Object> c = ReferenceJsonWriter.obj();
		c.put("caseId", caseId);
		c.put("sourceKind", "jvm-executed");
		c.put("description", description);
		c.put("upstream", ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.PATHFINDER_PATH,
				ReferenceJsonWriter.PATHFINDER_BLOB, "verbatim upstream source", SYMBOLS));
		c.put("entryPoint", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner " + ENTRY_ARGS);
		c.put("input", input);
		c.put("expected", expected);
		c.put("comparisonRule", "exact match of found/path cell sequence/getStep cell/full distance field; path null must not be treated as an empty path");
		c.put("limitations", ReferenceJsonWriter.strArray(List.of(
				limitation,
				"Path extends LinkedList<Integer>; the recorded order is the upstream insertion order from the start cell to the target.",
				"distance[from] can exceed the real step count because the n == from branch overwrites it without an improvement check; compare the cell sequence, not distance[from].")));
		cases.add(c);
	}

	private static Map<String, Object> pathJson(PathFinder.Path path, ReferenceGrid grid) {
		if (path == null) {
			return null;
		}
		List<Object> cells = new ArrayList<>(path.size());
		List<Object> coords = new ArrayList<>(path.size());
		for (Integer cell : path) {
			cells.add(cell);
			coords.add(grid.x(cell) + "," + grid.y(cell));
		}
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("length", path.size());
		m.put("cells", cells);
		m.put("coords", coords);
		return m;
	}

	private static List<Object> distanceJson(int[] distance, ReferenceGrid grid) {
		List<Object> rows = new ArrayList<>(grid.height);
		for (int y = 0; y < grid.height; y++) {
			List<Object> row = new ArrayList<>(grid.width);
			for (int x = 0; x < grid.width; x++) {
				row.add(distance[x + y * grid.width]);
			}
			rows.add(row);
		}
		return rows;
	}

	private static String describe(ReferenceGrid grid, int cell) {
		return "(" + grid.x(cell) + "," + grid.y(cell) + ")";
	}

	private static String pathSummary(PathFinder.Path path) {
		if (path == null) {
			return "null";
		}
		StringBuilder sb = new StringBuilder();
		sb.append(path.size()).append(" cell(s): ");
		boolean first = true;
		for (Integer cell : path) {
			if (!first) {
				sb.append(' ');
			}
			sb.append(cell);
			first = false;
		}
		return sb.toString();
	}

	private static String distanceSummary(int[] distance) {
		StringBuilder sb = new StringBuilder();
		sb.append('[');
		for (int i = 0; i < distance.length; i++) {
			if (i > 0) {
				sb.append(' ');
			}
			sb.append(distance[i]);
		}
		sb.append(']');
		return sb.toString();
	}
}
