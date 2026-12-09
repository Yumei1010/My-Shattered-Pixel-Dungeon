package com.myshatteredpixeldungeon.reference;

import com.watabou.noosa.Game;
import com.watabou.utils.Random;

import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

/**
 * RNG reference group (RNG-01..RNG-07 evidence).
 *
 * Executes the verbatim upstream com.watabou.utils.Random only. Nothing in this class
 * reproduces scrambleSeed, java.util.Random internals, or any distribution formula:
 * every recorded value is what the upstream code returned.
 */
final class RngReferenceSuite {

	private static final String GROUP = "rng";
	private static final String ENTRY_ARGS = "--group rng";
	private static final String SYMBOLS = String.join("; ",
			"com.watabou.utils.Random.pushGenerator(long)",
			"com.watabou.utils.Random.pushGenerator()",
			"com.watabou.utils.Random.popGenerator()",
			"com.watabou.utils.Random.resetGenerators()",
			"com.watabou.utils.Random.Float()",
			"com.watabou.utils.Random.Float(boolean)",
			"com.watabou.utils.Random.Float(float)",
			"com.watabou.utils.Random.Float(float,float)",
			"com.watabou.utils.Random.NormalFloat(float,float)",
			"com.watabou.utils.Random.Int()",
			"com.watabou.utils.Random.Int(boolean)",
			"com.watabou.utils.Random.Int(int)",
			"com.watabou.utils.Random.Int(int,boolean)",
			"com.watabou.utils.Random.Int(int,int)",
			"com.watabou.utils.Random.IntRange(int,int)",
			"com.watabou.utils.Random.NormalIntRange(int,int)",
			"com.watabou.utils.Random.Long()",
			"com.watabou.utils.Random.Long(boolean)");

	private static final long[] MIXED_SEEDS = {0L, 1L, -1L, Long.MIN_VALUE, Long.MAX_VALUE, 20250101L};

	private final List<Object> cases = new ArrayList<>();
	private final RawLog raw = new RawLog(GROUP);

	private RngReferenceSuite() {
	}

	static void generate(Path outputDir) throws Exception {
		new RngReferenceSuite().run(outputDir);
	}

	private void run(Path outputDir) throws Exception {
		Random.resetGenerators();
		raw.note("sourceKind jvm-executed: values come from verbatim upstream Random on a fixed JVM.");
		raw.note("Unseeded base-generator values (Float(false)/Int(false)/Long(false)) are not recorded as values; only structural isolation booleans are recorded.");

		for (long seed : MIXED_SEEDS) {
			addMixedCase(seed);
		}
		addUpperBoundCase();
		addNormalIntRangeCase();
		for (int bound : new int[]{1, 2, 3, 17, 1000}) {
			addPositiveBoundCase(bound);
		}
		for (int bound : new int[]{0, -1, Integer.MIN_VALUE}) {
			addNonPositiveBoundCase(bound);
		}
		addScopedParentChildCase();
		addScopedNestedCase();
		addScopedPopLastGuardCase();
		addBaseGeneratorIsolationCase();

		Map<String, Object> doc = ReferenceJsonWriter.groupHeader(GROUP);
		doc.put("entryClass", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner");
		doc.put("entryArgs", ENTRY_ARGS);
		doc.put("rawOutputFile", "raw.txt");
		doc.put("sources", ReferenceJsonWriter.arr(
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.RANDOM_PATH, ReferenceJsonWriter.RANDOM_BLOB,
						"verbatim upstream source compiled unmodified",
						SYMBOLS)));
		doc.put("diagnosticAdaptations", ReferenceJsonWriter.arr(
				adaptation("tools/reference/java/stubs/com/watabou/noosa/Game.java",
						"Random.popGenerator() calls com.watabou.noosa.Game.reportException(Throwable); the real class pulls in the libGDX/Android runtime.",
						"Recorder only: stores reported throwables in memory for the harness. No RNG, stack, path, FOV, or gameplay logic.")));
		doc.put("uncovered", ReferenceJsonWriter.arr(
				"Random.chances/shuffle/element wrappers are not covered by this group.",
				"Dungeon.seedForDepth (S01) needs the Android/Dungeon graph and is not covered here; RNG-09 stays open.",
				"The number of internal java.util.Random next() draws consumed by rejection sampling is not directly observable through the public API; it is implicitly covered because later values in the same scenario depend on the actual consume count."));
		doc.put("caseCount", cases.size());
		doc.put("cases", cases);
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("cases.json"), ReferenceJsonWriter.toPrettyJson(doc));
		ReferenceJsonWriter.writeUtf8Lf(outputDir.resolve("raw.txt"), raw.text());
	}

	// ---------------------------------------------------------------- cases

	private void addMixedCase(long seed) {
		List<Step> steps = List.of(
				new Step("IntMax", 1),
				new Step("IntMax", 2),
				new Step("IntMax", 3),
				new Step("IntMax", 17),
				new Step("IntMax", 1000),
				new Step("IntMinMax", 5, 17),
				new Step("IntRange", 3, 9),
				new Step("NormalIntRange", 0, 10),
				new Step("Int"),
				new Step("Long"),
				new Step("Float"),
				new Step("FloatMax", 4),
				new Step("FloatRange", -2, 2),
				new Step("NormalFloat", 0, 3),
				new Step("Long"));

		String caseId = "rng.seed." + seedLabel(seed) + ".mixed";
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("seed", ReferenceJsonWriter.longValue(seed));
		expected.put("steps", executeAndLog(caseId, seed, steps));
		expected.put("returnedRangeObservations", rangeObservations(seed));

		addCase(caseId,
				"Mixed Int/Long/Float sequence for one long seed; covers RNG-01, RNG-02, RNG-03, RNG-05, RNG-06.",
				ReferenceJsonWriter.ordered("seed", ReferenceJsonWriter.longValue(seed), "steps", describeSteps(steps)),
				expected,
				"exact match of every recorded value: ints in decimal, longs by dec+hex64, floats by raw IEEE-754 bitsHex32",
				List.of("java.util.Random scratch consumption inside nextInt(bound) is only observable through the continuation values.",
						"Float text field uses Float.toString(); bit comparison is authoritative."));
	}

	/**
	 * Extra observations for the same seed/step list: the returned values stay inside the
	 * documented ranges. This is a derived check over the executed values, not a reimplementation.
	 */
	private List<Object> rangeObservations(long seed) {
		Random.pushGenerator(seed);
		List<Object> obs = new ArrayList<>();
		try {
			for (int i = 0; i < 4; i++) {
				int b1 = Random.Int(1);
				int b2 = Random.Int(2);
				int b3 = Random.Int(3);
				int b17 = Random.Int(17);
				int b1000 = Random.Int(1000);
				int inRange = Random.Int(5, 17);
				int closed = Random.IntRange(3, 9);
				float f = Random.Float();
				Map<String, Object> row = ReferenceJsonWriter.obj();
				row.put("draw", i);
				row.put("intMax1", b1);
				row.put("intMax2", b2);
				row.put("intMax3", b3);
				row.put("intMax17", b17);
				row.put("intMax1000", b1000);
				row.put("intMinMax5_17", inRange);
				row.put("intRange3_9", closed);
				row.put("float", ReferenceJsonWriter.floatValue(f));
				row.put("inRange.intMax1", b1 == 0);
				row.put("inRange.intMax2", b2 >= 0 && b2 < 2);
				row.put("inRange.intMax3", b3 >= 0 && b3 < 3);
				row.put("inRange.intMax17", b17 >= 0 && b17 < 17);
				row.put("inRange.intMax1000", b1000 >= 0 && b1000 < 1000);
				row.put("inRange.intMinMax5_17", inRange >= 5 && inRange < 17);
				row.put("inRange.intRange3_9", closed >= 3 && closed <= 9);
				row.put("inRange.float", f >= 0f && f < 1f);
				obs.add(row);
			}
		} finally {
			Random.popGenerator();
		}
		return obs;
	}

	private void addUpperBoundCase() {
		long seed = 0L;
		List<Step> steps = new ArrayList<>();
		for (int i = 0; i < 6; i++) {
			steps.add(new Step("IntMinMax", 1, 5));
		}
		for (int i = 0; i < 6; i++) {
			steps.add(new Step("IntRange", 1, 5));
		}
		for (int i = 0; i < 4; i++) {
			steps.add(new Step("IntMax", 5));
		}
		String caseId = "rng.upper-bound.exclusive-vs-inclusive";
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("seed", ReferenceJsonWriter.longValue(seed));
		expected.put("steps", executeAndLog(caseId, seed, steps));
		expected.put("note", "Random.Int(1,5) upper bound is exclusive (1..4); Random.IntRange(1,5) upper bound is inclusive (1..5); Random.Int(5) is 0..4.");
		addCase(caseId,
				"Int(min,max) vs IntRange(min,max) vs Int(max) upper-bound semantics (RNG-05).",
				ReferenceJsonWriter.ordered("seed", ReferenceJsonWriter.longValue(seed), "steps", describeSteps(steps)),
				expected,
				"exact match of every recorded value",
				List.of("With six draws per form this is sample evidence, not a distribution proof; range membership is asserted per draw in expected.steps values."));
	}

	private void addNormalIntRangeCase() {
		long seed = -1L;
		List<Step> steps = new ArrayList<>();
		for (int i = 0; i < 8; i++) {
			steps.add(new Step("NormalIntRange", 0, 10));
		}
		steps.add(new Step("NormalIntRange", 5, 5));
		for (int i = 0; i < 4; i++) {
			steps.add(new Step("NormalFloat", 0, 1));
			steps.add(new Step("Float"));
		}
		String caseId = "rng.normal-int-range";
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("seed", ReferenceJsonWriter.longValue(seed));
		expected.put("steps", executeAndLog(caseId, seed, steps));
		expected.put("note", "NormalIntRange consumes two Float() draws then applies the source expression (int)((f1+f2)*(max-min+1)/2f); it is not an average of two int draws.");
		addCase(caseId,
				"NormalIntRange and NormalFloat consumption (RNG-06); NormalIntRange(5,5) is a degenerate band still consuming two floats.",
				ReferenceJsonWriter.ordered("seed", ReferenceJsonWriter.longValue(seed), "steps", describeSteps(steps)),
				expected,
				"exact match of every recorded value",
				List.of("Two-float consumption is evidenced by the following Float() values in the same scenario, not by an internal call counter."));
	}

	private void addPositiveBoundCase(int bound) {
		long seed = 1234567L;
		List<Step> steps = new ArrayList<>();
		for (int i = 0; i < 4; i++) {
			steps.add(new Step("IntMax", bound));
		}
		steps.add(new Step("Long"));
		steps.add(new Step("IntMax", 97));
		String caseId = "rng.int-max." + bound;
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("seed", ReferenceJsonWriter.longValue(seed));
		expected.put("steps", executeAndLog(caseId, seed, steps));
		expected.put("note", "Positive bound: values stay in [0,bound); continuation values depend on the rejection-sampling consume count.");
		addCase(caseId,
				"Random.Int(bound) for bound " + bound + " including non-power-of-two bounds (RNG-03).",
				ReferenceJsonWriter.ordered("seed", ReferenceJsonWriter.longValue(seed), "steps", describeSteps(steps)),
				expected,
				"exact match of every recorded value",
				List.of("Rejection-sampling draw counts are not exposed by the public API; they are covered implicitly by the continuation values."));
	}

	private void addNonPositiveBoundCase(int bound) {
		long seed = 0L;
		List<Step> continuation = List.of(
				new Step("IntMax", 3),
				new Step("Long"),
				new Step("Float"),
				new Step("Int"));
		List<Step> withNonPositive = new ArrayList<>();
		withNonPositive.add(new Step("IntMax", bound));
		withNonPositive.addAll(continuation);

		String caseId = "rng.int-max.non-positive." + bound;
		List<Object> baseline = executeAndLog(caseId + ".baseline", seed, continuation);
		List<Object> actual = executeAndLog(caseId, seed, withNonPositive);
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("seed", ReferenceJsonWriter.longValue(seed));
		expected.put("returned", valueOf(actual.get(0)));
		expected.put("continuation", actual.subList(1, actual.size()));
		expected.put("baselineContinuation", baseline);
		expected.put("returnsZero", isZero(valueOf(actual.get(0))));
		expected.put("consumedNothing", tailEquals(actual, baseline));
		addCase(caseId,
				"Random.Int(max) with max<=0 returns 0 and consumes no random value (RNG-04).",
				ReferenceJsonWriter.ordered("seed", ReferenceJsonWriter.longValue(seed), "bound", bound, "steps", describeSteps(withNonPositive)),
				expected,
				"returned value must be 0 and the continuation must equal the same-seed baseline without the call",
				List.of("Equality with the baseline is the only observable proof that no value was consumed.",
						"bound Integer.MIN_VALUE is included because Int(max<=0) short-circuits before the subtraction in Int(min,max)."));
	}

	private void addScopedParentChildCase() {
		long parentSeed = 1000L;
		long childSeed = 2000L;
		String caseId = "rng.scoped.parent-child";
		List<Object> parentPart1 = new ArrayList<>();
		List<Object> childPart = new ArrayList<>();
		List<Object> parentPart2 = new ArrayList<>();

		Random.pushGenerator(parentSeed);
		try {
			parentPart1 = drawAndLog(caseId + ".parent1", 4);
			Random.pushGenerator(childSeed);
			try {
				childPart = drawAndLog(caseId + ".child", 4);
			} finally {
				Random.popGenerator();
			}
			parentPart2 = drawAndLog(caseId + ".parent2", 4);
		} finally {
			Random.popGenerator();
		}

		List<Object> baselineParent = executeAndLog(caseId + ".baseline-parent", parentSeed, eightDraws());
		List<Object> combined = new ArrayList<>(parentPart1);
		combined.addAll(parentPart2);

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("parentSeed", ReferenceJsonWriter.longValue(parentSeed));
		expected.put("childSeed", ReferenceJsonWriter.longValue(childSeed));
		expected.put("parentBeforePush", parentPart1);
		expected.put("child", childPart);
		expected.put("parentAfterPop", parentPart2);
		expected.put("parentBaselineNoChild", baselineParent);
		expected.put("parentResumesAsBaseline", listEquals(combined, baselineParent));
		expected.put("childDiffersFromParentBaseline", !listEquals(childPart, baselineParent.subList(0, 4)));
		addCase(caseId,
				"Parent sample -> push child seed -> child draws -> pop -> parent continues (RNG-07).",
				ReferenceJsonWriter.ordered("parentSeed", ReferenceJsonWriter.longValue(parentSeed),
						"childSeed", ReferenceJsonWriter.longValue(childSeed),
						"parentDrawsBefore", 4, "childDraws", 4, "parentDrawsAfter", 4),
				expected,
				"parent sequence with a nested child scope must equal the same-seed parent-only baseline; the child scope must use its own seed",
				List.of("Stack size is not exposed by the public API; resume equality is the observable proof that no leakage occurred."));
	}

	private void addScopedNestedCase() {
		long rootSeed = 7L;
		long midSeed = 11L;
		long leafSeed = 13L;
		String caseId = "rng.scoped.nested-two-levels";
		List<Object> root1 = new ArrayList<>();
		List<Object> mid1 = new ArrayList<>();
		List<Object> leaf = new ArrayList<>();
		List<Object> mid2 = new ArrayList<>();
		List<Object> root2 = new ArrayList<>();

		Random.pushGenerator(rootSeed);
		try {
			root1 = drawAndLog(caseId + ".root1", 3);
			Random.pushGenerator(midSeed);
			try {
				mid1 = drawAndLog(caseId + ".mid1", 3);
				Random.pushGenerator(leafSeed);
				try {
					leaf = drawAndLog(caseId + ".leaf", 3);
				} finally {
					Random.popGenerator();
				}
				mid2 = drawAndLog(caseId + ".mid2", 3);
			} finally {
				Random.popGenerator();
			}
			root2 = drawAndLog(caseId + ".root2", 3);
		} finally {
			Random.popGenerator();
		}

		List<Object> rootBaseline = executeAndLog(caseId + ".baseline-root", rootSeed, sixDraws());
		List<Object> midBaseline = executeAndLog(caseId + ".baseline-mid", midSeed, sixDraws());
		List<Object> combinedRoot = new ArrayList<>(root1);
		combinedRoot.addAll(root2);
		List<Object> combinedMid = new ArrayList<>(mid1);
		combinedMid.addAll(mid2);

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("rootSeed", ReferenceJsonWriter.longValue(rootSeed));
		expected.put("midSeed", ReferenceJsonWriter.longValue(midSeed));
		expected.put("leafSeed", ReferenceJsonWriter.longValue(leafSeed));
		expected.put("rootBeforePush", root1);
		expected.put("midBeforeLeaf", mid1);
		expected.put("leaf", leaf);
		expected.put("midAfterLeafPop", mid2);
		expected.put("rootAfterPop", root2);
		expected.put("rootBaselineNoNesting", rootBaseline);
		expected.put("midBaselineNoLeaf", midBaseline);
		expected.put("rootResumesAsBaseline", listEquals(combinedRoot, rootBaseline));
		expected.put("midResumesAsBaseline", listEquals(combinedMid, midBaseline));
		addCase(caseId,
				"Two nested scoped generators: root -> mid -> leaf, pop leaf, continue mid, pop mid, continue root (RNG-07).",
				ReferenceJsonWriter.ordered("rootSeed", ReferenceJsonWriter.longValue(rootSeed),
						"midSeed", ReferenceJsonWriter.longValue(midSeed),
						"leafSeed", ReferenceJsonWriter.longValue(leafSeed),
						"drawsPerLevel", 3),
				expected,
				"each level must resume exactly as its own no-nesting baseline; no level may advance another level's stream",
				List.of("Pop on an already single-generator stack is covered separately by rng.scoped.pop-last-guard."));
	}

	private void addScopedPopLastGuardCase() {
		String caseId = "rng.scoped.pop-last-guard";
		Random.resetGenerators();
		Game.clearReportedExceptions();
		Random.popGenerator();
		List<Throwable> reported = Game.drainReportedExceptions();
		raw.line(caseId, "popGenerator() on the last generator reported " + reported.size() + " exception(s); stack still usable");

		boolean exceptionReported = reported.size() == 1;
		String message = exceptionReported ? reported.get(0).getMessage() : null;
		if (exceptionReported) {
			raw.line(caseId, "reported message: " + message);
		}

		float stillUsable;
		boolean floatUsable;
		try {
			stillUsable = Random.Float();
			floatUsable = stillUsable >= 0f && stillUsable < 1f;
		} catch (RuntimeException e) {
			floatUsable = false;
		}
		raw.line(caseId, "Float() after the refused pop returned a value in [0,1): " + floatUsable);

		long seed = 99L;
		List<Object> afterGuard = executeAndLog(caseId + ".after-guard", seed, List.of(
				new Step("IntMax", 50), new Step("Long"), new Step("Float")));

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("exceptionReported", exceptionReported);
		expected.put("reportedMessage", message);
		expected.put("reportedExceptionType", exceptionReported ? reported.get(0).getClass().getName() : null);
		expected.put("baseGeneratorStillUsable", floatUsable);
		expected.put("seededScenarioAfterGuard", afterGuard);
		addCase(caseId,
				"popGenerator() must not remove the unseeded base generator; upstream reports a RuntimeException instead (RNG-07 error path).",
				ReferenceJsonWriter.ordered("action", "resetGenerators(); popGenerator(); Float(); pushGenerator(99)+draws"),
				expected,
				"one reported exception with the upstream message, the base generator remains usable, and a later seeded scenario is reproducible",
				List.of("The reported value comes from the diagnostic Game stub recorder, not from an Android dialog.",
						"The unseeded base generator value itself is non-deterministic and is recorded only as an in-range boolean."));
	}

	private void addBaseGeneratorIsolationCase() {
		long seed = 424242L;
		String caseId = "rng.base-generator-isolation";
		List<Object> before = new ArrayList<>();
		List<Object> after = new ArrayList<>();
		Random.pushGenerator(seed);
		try {
			before = drawAndLog(caseId + ".before", 3);
			Random.Float(false);
			Random.Int(false);
			Random.Long(false);
			Random.Int(17, false);
			after = drawAndLog(caseId + ".after", 3);
		} finally {
			Random.popGenerator();
		}
		List<Object> baseline = executeAndLog(caseId + ".baseline", seed, sixDraws());
		List<Object> combined = new ArrayList<>(before);
		combined.addAll(after);

		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("seed", ReferenceJsonWriter.longValue(seed));
		expected.put("beforeUnseededCalls", before);
		expected.put("afterUnseededCalls", after);
		expected.put("baseline", baseline);
		expected.put("topSequenceUnchanged", listEquals(combined, baseline));
		addCase(caseId,
				"Float(false)/Int(false)/Long(false)/Int(max,false) consume the unseeded base generator only and must not advance the seeded top generator (S17 stack isolation).",
				ReferenceJsonWriter.ordered("seed", ReferenceJsonWriter.longValue(seed), "unseededCalls", 4, "seededDraws", 6),
				expected,
				"the seeded top-generator sequence must equal the same-seed baseline; unseeded values are deliberately not recorded",
				List.of("Base-generator values are non-deterministic in upstream, so this group never freezes them as golden data.",
						"Only the isolation property is frozen, which the upstream source guarantees via generators.peekLast()."));
	}

	// ---------------------------------------------------------------- helpers

	private List<Object> drawAndLog(String caseId, int count) {
		List<Object> out = new ArrayList<>(count);
		for (int i = 0; i < count; i++) {
			Map<String, Object> step = ReferenceJsonWriter.obj();
			step.put("op", "IntMax");
			step.put("argA", 100);
			Object value = Random.Int(100);
			step.put("value", value);
			out.add(step);
			raw.line(caseId, "IntMax(100) = " + RawLog.formatValue(value));
		}
		return out;
	}

	private List<Object> executeAndLog(String caseId, long seed, List<Step> steps) {
		List<Object> rows = new ArrayList<>(steps.size());
		Random.pushGenerator(seed);
		try {
			for (Step step : steps) {
				Map<String, Object> row = step.toJson();
				Object value = apply(step);
				row.put("value", value);
				rows.add(row);
				raw.line(caseId, describeStep(step) + " = " + RawLog.formatValue(value));
			}
		} finally {
			Random.popGenerator();
		}
		return rows;
	}

	private static Object apply(Step step) {
		switch (step.op) {
			case "Int":
				return Random.Int();
			case "IntMax":
				return Random.Int(step.a);
			case "IntMinMax":
				return Random.Int(step.a, step.b);
			case "IntRange":
				return Random.IntRange(step.a, step.b);
			case "NormalIntRange":
				return Random.NormalIntRange(step.a, step.b);
			case "Long":
				return ReferenceJsonWriter.longValue(Random.Long());
			case "Float":
				return ReferenceJsonWriter.floatValue(Random.Float());
			case "FloatMax":
				return ReferenceJsonWriter.floatValue(Random.Float((float) step.a));
			case "FloatRange":
				return ReferenceJsonWriter.floatValue(Random.Float((float) step.a, (float) step.b));
			case "NormalFloat":
				return ReferenceJsonWriter.floatValue(Random.NormalFloat((float) step.a, (float) step.b));
			default:
				throw new IllegalArgumentException("Unsupported RNG step: " + step.op);
		}
	}

	private static List<Object> describeSteps(List<Step> steps) {
		List<Object> rows = new ArrayList<>(steps.size());
		for (Step step : steps) {
			rows.add(step.toJson());
		}
		return rows;
	}

	private static String describeStep(Step step) {
		return switch (step.op) {
			case "Int" -> "Int()";
			case "IntMax" -> "Int(" + step.a + ")";
			case "IntMinMax" -> "Int(" + step.a + "," + step.b + ")";
			case "IntRange" -> "IntRange(" + step.a + "," + step.b + ")";
			case "NormalIntRange" -> "NormalIntRange(" + step.a + "," + step.b + ")";
			case "Long" -> "Long()";
			case "Float" -> "Float()";
			case "FloatMax" -> "Float((float)" + step.a + ")";
			case "FloatRange" -> "Float((float)" + step.a + ",(float)" + step.b + ")";
			case "NormalFloat" -> "NormalFloat((float)" + step.a + ",(float)" + step.b + ")";
			default -> throw new IllegalArgumentException("Unsupported RNG step: " + step.op);
		};
	}

	private static boolean tailEquals(List<Object> actual, List<Object> baseline) {
		if (actual.size() - 1 != baseline.size()) {
			return false;
		}
		for (int i = 0; i < baseline.size(); i++) {
			if (!actual.get(i + 1).equals(baseline.get(i))) {
				return false;
			}
		}
		return true;
	}

	private static boolean listEquals(List<Object> a, List<Object> b) {
		return a.equals(b);
	}

	private static boolean isZero(Object value) {
		return value instanceof Integer i && i == 0;
	}

	private static Object valueOf(Object stepRow) {
		return ((Map<?, ?>) stepRow).get("value");
	}

	private static String seedLabel(long seed) {
		return switch ((int) Long.signum(seed)) {
			case -1 -> "neg-" + Long.toString(seed).substring(1);
			case 0 -> "0";
			default -> Long.toString(seed);
		};
	}

	private static List<Step> eightDraws() {
		List<Step> steps = new ArrayList<>();
		for (int i = 0; i < 8; i++) {
			steps.add(new Step("IntMax", 100));
		}
		return steps;
	}

	private static List<Step> sixDraws() {
		List<Step> steps = new ArrayList<>();
		for (int i = 0; i < 6; i++) {
			steps.add(new Step("IntMax", 100));
		}
		return steps;
	}

	private void addCase(String caseId, String description, Object input, Object expected,
			String comparisonRule, List<String> limitations) {
		Map<String, Object> c = ReferenceJsonWriter.obj();
		c.put("caseId", caseId);
		c.put("sourceKind", "jvm-executed");
		c.put("description", description);
		c.put("upstream", ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.RANDOM_PATH,
				ReferenceJsonWriter.RANDOM_BLOB, "verbatim upstream source", SYMBOLS));
		c.put("entryPoint", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner " + ENTRY_ARGS);
		c.put("input", input);
		c.put("expected", expected);
		c.put("comparisonRule", comparisonRule);
		c.put("limitations", ReferenceJsonWriter.strArray(limitations));
		cases.add(c);
	}

	private static Map<String, Object> adaptation(String path, String reason, String limitation) {
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("path", path);
		m.put("reason", reason);
		m.put("limitation", limitation);
		return m;
	}

	/** One upstream call with its literal integer arguments. */
	private static final class Step {
		final String op;
		final int a;
		final int b;

		Step(String op) {
			this(op, 0, 0);
		}

		Step(String op, int a) {
			this(op, a, 0);
		}

		Step(String op, int a, int b) {
			this.op = op;
			this.a = a;
			this.b = b;
		}

		Map<String, Object> toJson() {
			Map<String, Object> m = ReferenceJsonWriter.obj();
			m.put("op", op);
			if (!"Int".equals(op) && !"Long".equals(op) && !"Float".equals(op)) {
				m.put("argA", a);
				if ("IntMinMax".equals(op) || "IntRange".equals(op) || "NormalIntRange".equals(op)
						|| "FloatRange".equals(op) || "NormalFloat".equals(op)) {
					m.put("argB", b);
				}
			}
			return m;
		}
	}
}
