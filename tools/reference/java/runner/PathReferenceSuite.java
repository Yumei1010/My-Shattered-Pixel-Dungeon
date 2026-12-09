package com.myshatteredpixeldungeon.reference;

import com.watabou.utils.PathFinder;

import java.nio.file.Path;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * Path-group reference fixtures (PATH-01..PATH-04 evidence).
 *
 * Executes the verbatim upstream com.watabou.utils.PathFinder on ASCII maps and records the exact
 * upstream results: full path (or null), getStep, and the distance field after each call.
 * No BFS, neighbour order or tie-break is reimplemented here.
 *
 * Every case registers the complete call program (setMapSize, find, getStep with map id, endpoints
 * and order) plus the map bytes it refers to, so the fixture is replayable from input alone.
 */
final class PathReferenceSuite {

	private static final String GROUP = "path";
	private static final String ENTRY_ARGS = "--group path";
	private static final String PF = "com.watabou.utils.PathFinder";
	private static final String SYMBOLS = String.join("; ",
			PF + ".setMapSize(int,int)",
			PF + ".find(int,int,boolean[])",
			PF + ".getStep(int,int,boolean[])",
			PF + ".distance (public static field, read only)");

	private static final String API_SET_MAP_SIZE = PF + ".setMapSize(int,int)";
	private static final String API_FIND = PF + ".find(int,int,boolean[])";
	private static final String API_GET_STEP = PF + ".getStep(int,int,boolean[])";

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
	/** No wall ring: the outer columns are passable, so the search must expand cells at x==0 / x==width-1. */
	private static final String[] M7_ALL_OPEN = {
			".......",
			".......",
			".......",
			".......",
			".......",
			".......",
			"......."
	};
	/**
	 * Top and bottom rows blocked, every middle row fully passable: the outer columns are expanded
	 * (so the row-start/end trim branches run) while the fixed-size BFS queue stays inside its
	 * width*height capacity.
	 */
	private static final String[] M7_BORDER_COLS = {
			"#######",
			".......",
			".......",
			".......",
			".......",
			".......",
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
	private static final String[] M9_ALL_OPEN = {
			".........",
			".........",
			".........",
			".........",
			".........",
			".........",
			".........",
			".........",
			"........."
	};
	private static final String[] M9_BORDER_COLS = {
			"#########",
			".........",
			".........",
			".........",
			".........",
			".........",
			".........",
			".........",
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
		raw.note("Every case lists setMapSize/find/getStep in order in input.calls, with the map id, endpoints and map bytes in input.maps.");
		raw.note("'path': null means the upstream find() returned no Path (from==to or unreachable); it is never converted to an empty list.");
		raw.note("The distance field is recorded after each successful find/getStep call. setMapSize and expected exceptions have no distance snapshot; capacity is width*height.");

		ReferenceGrid m7Open = ReferenceGrid.of(M7_OPEN);
		ReferenceGrid m7Split = ReferenceGrid.of(M7_SPLIT);
		ReferenceGrid m7Pinch = ReferenceGrid.of(M7_PINCH);
		ReferenceGrid m7Mask = ReferenceGrid.of(M7_MASK);
		ReferenceGrid m7AllOpen = ReferenceGrid.of(M7_ALL_OPEN);
		ReferenceGrid m7BorderCols = ReferenceGrid.of(M7_BORDER_COLS);
		ReferenceGrid m9Open = ReferenceGrid.of(M9_OPEN);
		ReferenceGrid m9Split = ReferenceGrid.of(M9_SPLIT);
		ReferenceGrid m9Branch = ReferenceGrid.of(M9_BRANCH);
		ReferenceGrid m9Pinch = ReferenceGrid.of(M9_PINCH);
		ReferenceGrid m9Mask = ReferenceGrid.of(M9_MASK);
		ReferenceGrid m9AllOpen = ReferenceGrid.of(M9_ALL_OPEN);
		ReferenceGrid m9BorderCols = ReferenceGrid.of(M9_BORDER_COLS);

		addFindAndStepCase("path.straight-7x7",
				"Straight line across an open 7x7 room walled by the outer ring (S18).",
				m7Open, 22, 26, false,
				"The walled ring keeps column 0 and column 6 impassable, so this case does not expand border cells; see path.open-border-* for that branch.");
		addFindAndStepCase("path.left-edge-7x7",
				"Vertical path along column 1, adjacent to the walled left column 0.",
				m7Open, 36, 8, false,
				"The endpoints are inner cells (x=1, not x=0) next to the wall ring; this exercises the wall-side column but NOT the row-start trim branch, because no cell at x==0 is ever expanded. The trim branch is covered by path.open-border-left-trim-7x7.");
		addFindAndStepCase("path.right-edge-7x7",
				"Vertical path along column width-2=5, adjacent to the walled right column 6.",
				m7Open, 12, 40, false,
				"The endpoints are inner cells (x=5, not x=6) next to the wall ring; this exercises the wall-side column but NOT the row-end trim branch, because no cell at x==width-1 is ever expanded. The trim branch is covered by path.open-border-right-trim-9x9.");
		addFindAndStepCase("path.from-equals-to-7x7",
				"from == to: upstream buildDistanceMap returns false immediately, find returns null and getStep returns -1 (PATH-01).",
				m7Open, 24, 24, false,
				"Because the map is never built, PathFinder.distance keeps whatever it held before. Here setMapSize just allocated a zero-filled array, so the recorded field is all zeros; in a reused workspace the previous search values would remain (see path.search-reset-7x7).");
		addFindAndStepCase("path.unreachable-7x7",
				"Target is sealed behind a full-height wall column: find returns null, getStep returns -1 (PATH-01).",
				m7Split, 22, 26, false,
				"The distance field keeps the partial values of the failed search, which is recorded verbatim.");
		addFindAndStepCase("path.diagonal-corner-pinch-7x7",
				"Diagonal move between two orthogonally blocked cells; upstream PathFinder has no anti-corner-cut rule (PATH-03).",
				m7Pinch, 16, 24, false,
				"Expected 1-step diagonal path; a project rule that forbids corner cutting would be a registered behaviour difference, not a PathFinder result.");
		addFindAndStepCase("path.start-mask-false-7x7",
				"Start cell has passable[from] == false: upstream still emits a path because buildDistanceMap special-cases n == from (PATH-04).",
				m7Mask, 23, 26, false,
				"Low-level behaviour only; whether an impassable start is a legal player intent belongs to a project-contract test.");
		addFindAndStepCase("path.target-mask-false-7x7",
				"Target cell has passable[to] == false: upstream seeds distance[to] = 0 regardless, so a path is still produced (PATH-04).",
				m7Mask, 22, 23, false,
				"Low-level behaviour only; the project must define its own target-validity contract.");

		addFindAndStepCase("path.straight-9x9",
				"Straight line across an open 9x9 room walled by the outer ring (S18).",
				m9Open, 37, 43, false,
				"The walled ring keeps the outer columns impassable; see path.open-border-* for border expansion.");
		addFindAndStepCase("path.equal-branches-9x9",
				"Three-cell wall stub forces two equal-length routes around it; the selected route exposes the upstream neighbour order (PATH-02).",
				m9Branch, 37, 43, false,
				"Both routes have the same length, so only the exact cell sequence (and full distance field) disproves a tie-break difference.");
		addFindAndStepCase("path.left-edge-9x9",
				"9x9 variant of the vertical path along column 1.",
				m9Open, 64, 10, false,
				"Endpoints are inner cells; no cell at x==0 is expanded, so the row-start trim branch is not covered here.");
		addFindAndStepCase("path.right-edge-9x9",
				"9x9 variant of the vertical path along column width-2=7.",
				m9Open, 16, 70, false,
				"Endpoints are inner cells; no cell at x==width-1 is expanded, so the row-end trim branch is not covered here.");
		addFindAndStepCase("path.unreachable-9x9",
				"9x9 variant of the sealed-target case (PATH-01).",
				m9Split, 37, 43, false,
				"Full failed-search distance field is recorded.");
		addFindAndStepCase("path.diagonal-corner-pinch-9x9",
				"9x9 variant of the diagonal corner pinch (PATH-03).",
				m9Pinch, 40, 50, false,
				"A path produced through the pinch is upstream behaviour; changing it is a project decision.");
		addFindAndStepCase("path.from-equals-to-9x9",
				"9x9 variant of from == to (PATH-01).",
				m9Open, 40, 40, false,
				"Distance field must still be the untouched zero-filled array allocated by setMapSize.");
		addFindAndStepCase("path.start-mask-false-9x9",
				"9x9 variant of passable[start] == false (PATH-04).",
				m9Mask, 40, 43, false,
				"Low-level behaviour only.");
		addFindAndStepCase("path.target-mask-false-9x9",
				"9x9 variant of passable[target] == false (PATH-04).",
				m9Mask, 37, 40, false,
				"Low-level behaviour only.");

		// Row-start / row-end boundary trim: these maps keep the outer columns passable, so the
		// search really expands cells at x==0 and x==width-1 and the trim branches run.
		addFindAndStepCase("path.open-border-left-trim-7x7",
				"Border-column 7x7 map (top/bottom rows blocked, middle rows fully passable) with the target on column 0: the BFS expands cells at x==0, so buildDistanceMap runs the row-start trim branch (step % width == 0 -> skip dirLR[0..2]).",
				m7BorderCols, 25, 21, true,
				"from must stay strictly inside the grid because find()'s greedy walk reads distance[s + dir[i]] without bounds checks; only the target sits on the border column. Without the trim, neighbour indices would wrap between rows and the recorded distance field would change.");
		addFindAndStepCase("path.open-border-right-trim-9x9",
				"Border-column 9x9 map with the target on column width-1=8: the BFS expands cells at x==width-1, so the row-end trim branch ((step+1) % width == 0 -> drop the last three dirLR entries) runs.",
				m9BorderCols, 40, 44, true,
				"Same wrap-around sensitivity as the 7x7 variant; from stays interior so the greedy walk cannot index outside the array.");
		addFindAndStepCase("path.open-border-wrap-guard-7x7",
				"Border-column 7x7 map with the target at (0,1): the BFS must skip negative wrap indices (n >= 0 guard) and still expand column 0.",
				m7BorderCols, 33, 7, true,
				"A missing wrap guard would either throw or create bogus row-crossing adjacencies; the Chebyshev property is the sensitivity check.");

		addAllPassableOverflowCase(m7AllOpen);

		addSearchResetCase(m7Open, m7Split);

		Map<String, Object> doc = ReferenceJsonWriter.groupHeader(GROUP);
		doc.put("entryClass", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner");
		doc.put("entryArgs", ENTRY_ARGS);
		doc.put("rawOutputFile", "raw.txt");
		doc.put("mapLegend", "'#' = passable[cell] false; '.' = passable[cell] true");
		doc.put("passableDerivation", "passable[cell] = mapRows[y].charAt(x) != '#' with cell = x + y*width; the same boolean[] instance is passed to find and getStep.");
		doc.put("programFormat", ReferenceJsonWriter.strArray(List.of(
				"input.maps is a table of named ASCII maps (id -> {width, height, rows}); every map a case uses is listed there.",
				"input.calls is the ordered program: {callId, api, args?, mapId?, from?, to?, label?}.",
				"setMapSize(int,int) records its two arguments and resets the static workspace; find/getStep record the map id plus from/to cells (cell, x, y).",
				"Replay by calling the listed APIs in order with args, using the passable array derived from the referenced map.",
				"expected.results is ordered and keyed by callId: setMapSize returns {returns:void}, find returns {value:{found,path}}, getStep returns {value:{getStep}}.",
				"expected.distanceAfterCall is ordered and keyed by callId; it is the PathFinder.distance field read immediately after that call (rows of width ints).")));
		doc.put("frozenObservations", ReferenceJsonWriter.strArray(List.of(
				"distance[from] is not the shortest step count: buildDistanceMap assigns distance[n] unconditionally for n == from, so a later-processed neighbour overwrites the value. In path.straight-7x7 distance[from] = 5 while the returned path takes 4 steps and the best neighbour distance is 3. Do not use distance[from] as a path-length check.",
				"path == null is upstream's only 'no path' representation; from == to and a genuinely unreachable target both produce null, so the caller must keep AlreadyAtTarget separate from unreachable.",
				"setMapSize() reallocates distance without filling it. from == to returns before the maxVal copy and preserves the previous workspace; an unreachable search still rebuilds a partial distance field.",
				"The row-start/row-end trim branches only run when the search expands outer-column cells. path.open-border-* opens the side columns while keeping the top/bottom rows blocked; these are low-level probes outside the project's wall-ring input contract.")));
		doc.put("sources", ReferenceJsonWriter.arr(
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.PATHFINDER_PATH, ReferenceJsonWriter.PATHFINDER_BLOB,
						"verbatim upstream source compiled unmodified", SYMBOLS),
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.BARRAY_PATH, ReferenceJsonWriter.BARRAY_BLOB,
						"verbatim upstream source compiled unmodified; used by getStepBack/queued reset paths only",
						"com.watabou.utils.BArray.setFalse(boolean[])")));
		doc.put("diagnosticAdaptations", ReferenceJsonWriter.arr());
		doc.put("uncovered", ReferenceJsonWriter.strArray(List.of(
				"getStepBack, buildEscapeDistanceMap, the multi-goal buildDistanceMap and the limited-range overload are compiled but not exercised by this group; they stay open for a later task.",
				"PATH-05 (two different maps alternating) is a project-contract item and is not provable with a single static PathFinder workspace.",
				"Player-level legality (visited/mapped, occupancy, size) belongs to the project layer, not to this low-level fixture.")));
		doc.put("caseCount", cases.size());
		doc.put("cases", cases);
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("cases.json"), ReferenceJsonWriter.toPrettyJson(doc));
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("raw.txt"), raw.text());
	}

	// ---------------------------------------------------------------- case builders

	private void addFindAndStepCase(String caseId, String description, ReferenceGrid grid,
			int fromCell, int toCell, boolean chebyshevCheck, String limitation) {
		Case c = new Case(caseId, raw);
		String mapId = c.register(grid);
		c.setMapSize(mapId, grid);
		c.find(mapId, grid, fromCell, toCell, "find");
		c.getStep(mapId, grid, fromCell, toCell, "getStep");

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("passableAtFrom", c.passable(mapId)[fromCell]);
		assertions.put("passableAtTo", c.passable(mapId)[toCell]);
		if (chebyshevCheck) {
			assertions.put("distanceEqualsChebyshevExceptFrom", c.chebyshevExceptFrom(mapId, grid, fromCell, toCell));
			assertions.put("borderColumnCellsWithFiniteDistance", c.borderColumnCells(mapId, grid));
			assertions.put("pathLengthEqualsChebyshev", c.pathLengthEqualsChebyshev(mapId, grid, toCell));
		}
		addCaseCase(c, description, limitation, assertions);
	}

	private void addSearchResetCase(ReferenceGrid open, ReferenceGrid split) {
		String caseId = "path.search-reset-7x7";
		Case c = new Case(caseId, raw);
		String openId = c.register(open);
		String splitId = c.register(split);
		c.setMapSize(openId, open);
		c.find(openId, open, 22, 26, "search1 on the open map");
		c.find(splitId, split, 22, 26, "search2 on the split map (same 7x7 size, no setMapSize)");
		c.find(openId, open, 24, 24, "search3 with from==to on the open map");
		c.find(openId, open, 22, 26, "search4 repeating search1 on the open map");

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("repeatPathEqualsFirst", java.util.Objects.equals(c.pathOf("c2"), c.pathOf("c5")));
		assertions.put("repeatDistanceEqualsFirst", c.distanceOf("c2").equals(c.distanceOf("c5")));
		assertions.put("failedSearchKeepsWorkspaceAfterFromEqualsTo", c.distanceOf("c3").equals(c.distanceOf("c4")));
		assertions.put("fromEqualsToReturnedNull", Boolean.FALSE.equals(c.foundOf("c4")));

		addCaseCase(c,
				"A reachable search, a failed search, a from==to call and a repeated search share one static workspace; no previous result may leak into the repeated search (PATH-01).",
				"The second search uses a different 7x7 map of the same size without setMapSize, which is exactly the shared-workspace condition under test.",
				assertions);
	}

	/**
	 * Records what happens on a map with no impassable cells at all: PathFinder's queue has exactly
	 * width*height slots, so a run that can reach every cell plus the repeated n == from enqueues
	 * overflows it. This is real upstream behaviour on a valid passable[] input, recorded as an
	 * observed exception rather than repaired.
	 */
	private void addAllPassableOverflowCase(ReferenceGrid grid) {
		String caseId = "path.all-passable-queue-overflow-7x7";
		Case c = new Case(caseId, raw);
		String mapId = c.register(grid);
		c.setMapSize(mapId, grid);
		c.findThrowing(mapId, grid, 21, 27, "find on a fully passable map");

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("note", "PathFinder keeps queue/queued/distance as fixed width*height arrays. With every cell passable, the BFS can enqueue more entries than the queue holds and the call throws; upstream levels always keep the outer ring impassable, so the trim branches are exercised with the border-column maps instead.");
		assertions.put("workspaceIsStaticAndReused", true);

		Map<String, Object> c0 = ReferenceJsonWriter.obj();
		c0.put("caseId", c.caseId);
		c0.put("sourceKind", "jvm-executed");
		c0.put("description", "Fully passable 7x7 map (no wall ring) overflows the fixed-size PathFinder queue: the thrown exception is recorded verbatim.");
		c0.put("upstream", ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.PATHFINDER_PATH,
				ReferenceJsonWriter.PATHFINDER_BLOB, "verbatim upstream source", SYMBOLS));
		c0.put("entryPoint", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner " + ENTRY_ARGS);
		c0.put("input", c.inputJson());
		c0.put("expected", c.expectedJson(assertions));
		c0.put("comparisonRule", "exact match of the thrown exception type and message; no path or distance field is recorded because the static workspace was left mid-build");
		c0.put("limitations", ReferenceJsonWriter.strArray(List.of(
				"The harness catches the throwable so generation can continue; it does not change PathFinder or its visibility.",
				"distance after this call is an intermediate state of a failed build and is deliberately not frozen as reference data.",
				"This documents an upstream capacity limit, not a project requirement: a port must not silently treat a fully passable map as supported.")));
		cases.add(c0);
	}

	private void addCaseCase(Case c, String description, String limitation, Map<String, Object> assertions) {
		Map<String, Object> c0 = ReferenceJsonWriter.obj();
		c0.put("caseId", c.caseId);
		c0.put("sourceKind", "jvm-executed");
		c0.put("description", description);
		c0.put("upstream", ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.PATHFINDER_PATH,
				ReferenceJsonWriter.PATHFINDER_BLOB, "verbatim upstream source", SYMBOLS));
		c0.put("entryPoint", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner " + ENTRY_ARGS);
		c0.put("input", c.inputJson());
		c0.put("expected", c.expectedJson(assertions));
		c0.put("comparisonRule", "exact match of each recorded result and successful find/getStep distance snapshot; setMapSize and expected exceptions have no snapshot; path null must not be treated as an empty path");
		c0.put("limitations", ReferenceJsonWriter.strArray(List.of(
				limitation,
				"Path extends LinkedList<Integer>; the recorded order is the upstream insertion order from the start cell to the target.",
				"distance[from] can exceed the real step count because the n == from branch overwrites it without an improvement check; compare the cell sequence, not distance[from].")));
		cases.add(c0);
	}

	// ---------------------------------------------------------------- recording helper

	/** Builds the replayable program and result records for one case. */
	private static final class Case {
		final String caseId;
		final RawLog raw;
		final Map<String, Object> maps = new LinkedHashMap<>();
		final Map<String, ReferenceGrid> grids = new LinkedHashMap<>();
		final Map<String, boolean[]> passable = new LinkedHashMap<>();
		final CallLog log;
		final List<Object> distances = new ArrayList<>();

		Case(String caseId, RawLog raw) {
			this.caseId = caseId;
			this.raw = raw;
			this.log = new CallLog(caseId, raw, "c");
		}

		String register(ReferenceGrid grid) {
			for (Map.Entry<String, ReferenceGrid> entry : grids.entrySet()) {
				if (entry.getValue().rows().equals(grid.rows())) {
					return entry.getKey();
				}
			}
			String id = "m" + (grids.size() + 1);
			grids.put(id, grid);
			passable.put(id, grid.passable());
			Map<String, Object> entry = ReferenceJsonWriter.obj();
			entry.put("width", grid.width);
			entry.put("height", grid.height);
			entry.put("rows", ReferenceJsonWriter.strArray(grid.rows()));
			maps.put(id, entry);
			return id;
		}

		boolean[] passable(String mapId) {
			return passable.get(mapId);
		}

		void setMapSize(String mapId, ReferenceGrid grid) {
			Map<String, Object> callExtra = ReferenceJsonWriter.obj();
			callExtra.put("mapId", mapId);
			log.record(API_SET_MAP_SIZE, List.of(grid.width, grid.height), CallLog.VOID,
					"workspace size for " + mapId, null, callExtra);
			PathFinder.setMapSize(grid.width, grid.height);
		}

		void find(String mapId, ReferenceGrid grid, int fromCell, int toCell, String label) {
			Map<String, Object> callExtra = ReferenceJsonWriter.obj();
			callExtra.put("mapId", mapId);
			callExtra.put("from", grid.describe(fromCell));
			callExtra.put("to", grid.describe(toCell));
			boolean[] field = passable(mapId);
			PathFinder.Path path = PathFinder.find(fromCell, toCell, field);
			int[] snapshot = PathFinder.distance.clone();

			Map<String, Object> result = ReferenceJsonWriter.obj();
			result.put("found", path != null);
			result.put("path", pathJson(path, grid));
			log.record(API_FIND, List.of(fromCell, toCell), result, label, null, callExtra, pathSummary(path));
			recordDistance(snapshot, grid);
			raw.line(caseId, "distance after call " + log.resultsJson().size() + " -> " + distanceSummary(snapshot));
		}

		void getStep(String mapId, ReferenceGrid grid, int fromCell, int toCell, String label) {
			Map<String, Object> callExtra = ReferenceJsonWriter.obj();
			callExtra.put("mapId", mapId);
			callExtra.put("from", grid.describe(fromCell));
			callExtra.put("to", grid.describe(toCell));
			boolean[] field = passable(mapId);
			int step = PathFinder.getStep(fromCell, toCell, field);
			int[] snapshot = PathFinder.distance.clone();

			Map<String, Object> result = ReferenceJsonWriter.obj();
			result.put("getStep", grid.describe(step));
			log.record(API_GET_STEP, List.of(fromCell, toCell), result, label, null, callExtra,
					"getStep cell=" + step + " (" + grid.x(step) + "," + grid.y(step) + ")");
			recordDistance(snapshot, grid);
			raw.line(caseId, "distance after call " + log.resultsJson().size() + " -> " + distanceSummary(snapshot));
		}

		/** Runs find() on an input that is expected to throw, and records the throwable. */
		void findThrowing(String mapId, ReferenceGrid grid, int fromCell, int toCell, String label) {
			Map<String, Object> callExtra = ReferenceJsonWriter.obj();
			callExtra.put("mapId", mapId);
			callExtra.put("from", grid.describe(fromCell));
			callExtra.put("to", grid.describe(toCell));
			boolean[] field = passable(mapId);
			Throwable thrown = null;
			try {
				PathFinder.find(fromCell, toCell, field);
			} catch (Throwable t) {
				thrown = t;
			}
			if (thrown == null) {
				throw new IllegalStateException("Expected " + caseId + " to throw from PathFinder.find, but it returned normally");
			}

			Map<String, Object> exception = ReferenceJsonWriter.obj();
			exception.put("type", thrown.getClass().getName());
			exception.put("message", thrown.getMessage());
			Map<String, Object> result = ReferenceJsonWriter.obj();
			result.put("throws", exception);
			log.record(API_FIND, List.of(fromCell, toCell), result, label, null, callExtra,
					"threw " + thrown.getClass().getName() + ": " + thrown.getMessage());
		}

		private void recordDistance(int[] distance, ReferenceGrid grid) {
			Map<String, Object> entry = ReferenceJsonWriter.obj();
			entry.put("callId", "c" + (log.resultsJson().size()));
			entry.put("rows", distanceJson(distance, grid));
			distances.add(entry);
		}

		Object pathOf(String callId) {
			return valueField(callId, "path");
		}

		boolean pathLengthEqualsChebyshev(String mapId, ReferenceGrid grid, int toCell) {
			Map<?, ?> path = (Map<?, ?>) pathOf(callIdForLastFind());
			if (path == null) {
				return false;
			}
			int steps = ((Number) path.get("length")).intValue();
			int fromCell = cellOfCall(callIdForLastFind(), "from");
			int expected = Math.max(Math.abs(grid.x(fromCell) - grid.x(toCell)), Math.abs(grid.y(fromCell) - grid.y(toCell)));
			return steps == expected;
		}

		private int cellOfCall(String callId, String field) {
			for (Object call : log.callsJson()) {
				Map<?, ?> map = (Map<?, ?>) call;
				if (callId.equals(map.get("callId"))) {
					Object value = map.get(field);
					if (value instanceof Map<?, ?> cell) {
						return ((Number) cell.get("cell")).intValue();
					}
				}
			}
			throw new IllegalArgumentException("no call field " + field + " for " + callId);
		}

		Object distanceOf(String callId) {
			for (Object entry : distances) {
				Map<?, ?> map = (Map<?, ?>) entry;
				if (callId.equals(map.get("callId"))) {
					return map.get("rows");
				}
			}
			throw new IllegalArgumentException("no distance recorded for " + callId);
		}

		Object foundOf(String callId) {
			return valueField(callId, "found");
		}

		/** Reads a field of the value object of the given call result. */
		private Object valueField(String callId, String field) {
			Object value = fieldOf(callId, "value");
			if (!(value instanceof Map<?, ?> map)) {
				throw new IllegalArgumentException("call " + callId + " has no value object");
			}
			return map.get(field);
		}

		private Object fieldOf(String callId, String field) {
			for (Object result : log.resultsJson()) {
				Map<?, ?> map = (Map<?, ?>) result;
				if (callId.equals(map.get("callId"))) {
					return map.get(field);
				}
			}
			throw new IllegalArgumentException("no result recorded for " + callId);
		}

		/**
		 * Checks the recorded field against Chebyshev distance from the target for every cell the search
		 * actually reached. Cells left at Integer.MAX_VALUE are simply outside the explored radius
		 * (buildDistanceMap stops as soon as it dequeues from), and from is skipped because the
		 * `n == from` branch overwrites distance[from] without an improvement check.
		 */
		boolean chebyshevExceptFrom(String mapId, ReferenceGrid grid, int fromCell, int toCell) {
			List<Object> rows = (List<Object>) distanceOf(callIdForLastFind());
			int toX = grid.x(toCell);
			int toY = grid.y(toCell);
			int compared = 0;
			for (int y = 0; y < grid.height; y++) {
				List<Object> row = (List<Object>) rows.get(y);
				for (int x = 0; x < grid.width; x++) {
					int cell = x + y * grid.width;
					if (cell == fromCell || grid.isWall(cell)) {
						continue;
					}
					int recorded = (Integer) row.get(x);
					if (recorded == Integer.MAX_VALUE) {
						continue;
					}
					int expected = Math.max(Math.abs(x - toX), Math.abs(y - toY));
					if (recorded != expected) {
						return false;
					}
					compared++;
				}
			}
			return compared > 0;
		}

		List<Object> borderColumnCells(String mapId, ReferenceGrid grid) {
			List<Object> rows = (List<Object>) distanceOf(callIdForLastFind());
			List<Object> cells = new ArrayList<>();
			for (int y = 0; y < grid.height; y++) {
				List<Object> row = (List<Object>) rows.get(y);
				for (int x : new int[]{0, grid.width - 1}) {
					Object value = row.get(x);
					if (value instanceof Integer v && v != Integer.MAX_VALUE) {
						cells.add(x + y * grid.width);
					}
				}
			}
			return cells;
		}

		private String callIdForLastFind() {
			for (int i = log.resultsJson().size() - 1; i >= 0; i--) {
				Map<?, ?> result = (Map<?, ?>) log.resultsJson().get(i);
				Object value = result.get("value");
				if (value instanceof Map<?, ?> map && map.containsKey("found")) {
					return (String) result.get("callId");
				}
			}
			throw new IllegalStateException("case " + caseId + " has no find call");
		}

		Map<String, Object> inputJson() {
			Map<String, Object> input = ReferenceJsonWriter.obj();
			input.put("programFormat", "see group.programFormat");
			input.put("maps", maps);
			input.put("calls", log.callsJson());
			return input;
		}

		Map<String, Object> expectedJson(Map<String, Object> assertions) {
			Map<String, Object> expected = ReferenceJsonWriter.obj();
			expected.put("results", log.resultsJson());
			expected.put("distanceAfterCall", distances);
			expected.put("assertions", assertions);
			return expected;
		}
	}

	// ---------------------------------------------------------------- formatting helpers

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

	/** Compact path text for raw.txt: the full cell sequence, or 'null'. */
	private static String pathSummary(PathFinder.Path path) {
		if (path == null) {
			return "found=false path=null";
		}
		StringBuilder sb = new StringBuilder("found=true path=" + path.size() + " cells [");
		for (int i = 0; i < path.size(); i++) {
			if (i > 0) {
				sb.append(' ');
			}
			sb.append(path.get(i));
		}
		sb.append(']');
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
