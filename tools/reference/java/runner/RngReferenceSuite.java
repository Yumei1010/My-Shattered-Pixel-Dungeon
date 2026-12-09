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
 * Executes the verbatim upstream com.watabou.utils.Random only. Nothing here reproduces
 * scrambleSeed, java.util.Random internals or a distribution formula: every recorded value is
 * what the upstream code returned.
 *
 * Every case registers an explicit call program (API signature + literal arguments + order) so the
 * fixture can be replayed from {@code input} alone. Comparison baselines are separate programs.
 */
final class RngReferenceSuite {

	private static final String GROUP = "rng";
	private static final String ENTRY_ARGS = "--group rng";
	private static final String API = "com.watabou.utils.Random";
	private static final String SYMBOLS = String.join("; ",
			API + ".pushGenerator(long)",
			API + ".pushGenerator()",
			API + ".popGenerator()",
			API + ".resetGenerators()",
			API + ".Float()",
			API + ".Float(boolean)",
			API + ".Float(float)",
			API + ".Float(float,float)",
			API + ".NormalFloat(float,float)",
			API + ".Int()",
			API + ".Int(boolean)",
			API + ".Int(int)",
			API + ".Int(int,boolean)",
			API + ".Int(int,int)",
			API + ".IntRange(int,int)",
			API + ".NormalIntRange(int,int)",
			API + ".Long()",
			API + ".Long(boolean)");

	/** 2^30 + 1: a large non-power-of-two bound whose per-draw rejection probability is about 50%. */
	private static final int LARGE_BOUND = 1073741825;
	/** Seed whose first Int(1073741825) draw is rejected and retried (verified by the case itself). */
	private static final long LARGE_BOUND_SEED = 2L;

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
		raw.note("Every case lists its full call program in input.programs (callId/api/args/label, in order).");
		raw.note("expected.results is keyed by callId; 'returns: void' means the API returns nothing.");
		raw.note("Unseeded base-generator values (Float(false)/Int(false)/Long(false)/Int(max,false)) and pushGenerator() children are non-deterministic in upstream: their values are not recorded (nondeterministic=true) and only structural properties are frozen.");

		for (long seed : MIXED_SEEDS) {
			addMixedCase(seed);
		}
		addUpperBoundCase();
		addNormalIntRangeCase();
		for (int bound : new int[]{1, 2, 3, 17, 1000}) {
			addPositiveBoundCase(bound);
		}
		addLargeBoundRejectionCase();
		for (int bound : new int[]{0, -1, Integer.MIN_VALUE}) {
			addNonPositiveBoundCase(bound);
		}
		addScopedParentChildCase();
		addScopedNestedCase();
		addScopedUnseededChildCase();
		addScopedPopLastGuardCase();
		addBaseGeneratorIsolationCase();

		Map<String, Object> doc = ReferenceJsonWriter.groupHeader(GROUP);
		doc.put("entryClass", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner");
		doc.put("entryArgs", ENTRY_ARGS);
		doc.put("rawOutputFile", "raw.txt");
		doc.put("programFormat", ReferenceJsonWriter.strArray(List.of(
				"input.programs is an object of named programs; each program is an ordered array of call records.",
				"A call record is {callId, api, args, label?}: api is the exact upstream signature, args are the literal arguments in declaration order (longs as dec+hex64, floats as bitsHex32+text).",
				"Replay a program by calling the listed APIs in order with the listed arguments, starting from a freshly reset Random (unseeded base generator present, no seeded generator pushed).",
				"expected.results is an ordered array keyed by callId: {returns:void} means the API returns nothing, {value:...} is the returned value, plus optional properties of that value such as withinBounds.",
				"{nondeterministic:true, recorded:false} means the returned value is intentionally not frozen because upstream makes it non-deterministic; the remaining fields are structural observations only.",
				"expected.assertions holds cross-program facts (for example 'the parent sequence with a nested child equals the parent-only baseline program').")));
		doc.put("sources", ReferenceJsonWriter.arr(
				ReferenceJsonWriter.sourceRef(ReferenceJsonWriter.RANDOM_PATH, ReferenceJsonWriter.RANDOM_BLOB,
						"verbatim upstream source compiled unmodified",
						SYMBOLS)));
		doc.put("diagnosticAdaptations", ReferenceJsonWriter.arr(
				adaptation("tools/reference/java/stubs/com/watabou/noosa/Game.java",
						"Random.popGenerator() calls com.watabou.noosa.Game.reportException(Throwable); the real class pulls in the libGDX/Android runtime.",
						"Recorder only: stores reported throwables in memory for the harness. No RNG, stack, path, FOV, or gameplay logic.")));
		doc.put("uncovered", ReferenceJsonWriter.strArray(List.of(
				"Random.chances/shuffle/element/index/oneOf wrappers are compiled but not exercised by this group.",
				"Random.Long(long) and Random.InvNormalIntRange are compiled but not exercised by this group.",
				"Dungeon.seedForDepth (S01) needs the Android/Dungeon graph and is not covered here; RNG-09 stays open.",
				"The number of internal java.util.Random next(31) draws consumed by rejection sampling is not exposed by the public API. For rng.int-max.rejection-1073741825 it is derived from a second recorded program of plain Int() calls (next(31) = next(32) >>> 1 at the same generator state) and cross-checked against the recorded continuation; the derived number is a documented observation, never an oracle input or a fabricated counter.")));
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
		Calls calls = new Calls(caseId, raw, "c");
		calls.pushSeeded(seed, "scenario start");
		for (Step step : steps) {
			calls.draw(step, null);
		}
		calls.pop("scenario end");

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("drawCount", steps.size());
		assertions.put("seedIsFixedInput", true);

		addCase(caseId,
				"Mixed Int/Long/Float sequence for one long seed; covers RNG-01, RNG-02, RNG-03, RNG-05, RNG-06.",
				programs(ReferenceJsonWriter.ordered("scenario", calls.log.callsJson())),
				expected(calls, assertions),
				"exact match of every recorded value: ints in decimal, longs by dec+hex64, floats by raw IEEE-754 bitsHex32; withinBounds must stay true",
				List.of("java.util.Random scratch consumption inside nextInt(bound) is only observable through the continuation values.",
						"Float text field uses Float.toString(); bit comparison is authoritative."));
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
		Calls calls = new Calls(caseId, raw, "c");
		calls.pushSeeded(seed, "scenario start");
		for (Step step : steps) {
			calls.draw(step, null);
		}
		calls.pop("scenario end");
		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("note", "Int(1,5) upper bound is exclusive (1..4); IntRange(1,5) upper bound is inclusive (1..5); Int(5) is 0..4.");
		addCase(caseId,
				"Int(min,max) vs IntRange(min,max) vs Int(max) upper-bound semantics (RNG-05).",
				programs(ReferenceJsonWriter.ordered("scenario", calls.log.callsJson())),
				expected(calls, assertions),
				"exact match of every recorded value and of every withinBounds property",
				List.of("Six draws per form give per-draw range evidence in this sample; this is not a distribution proof."));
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
		Calls calls = new Calls(caseId, raw, "c");
		calls.pushSeeded(seed, "scenario start");
		for (Step step : steps) {
			calls.draw(step, null);
		}
		calls.pop("scenario end");
		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("note", "NormalIntRange consumes two Float() draws then applies the source expression (int)((f1+f2)*(max-min+1)/2f); it is not an average of two int draws.");
		assertions.put("degenerateBandReturnsMin", true);
		addCase(caseId,
				"NormalIntRange and NormalFloat consumption (RNG-06); NormalIntRange(5,5) is a degenerate band that still consumes two floats.",
				programs(ReferenceJsonWriter.ordered("scenario", calls.log.callsJson())),
				expected(calls, assertions),
				"exact match of every recorded value",
				List.of("Two-float consumption is evidenced by the following Float() values in the same program, not by an internal call counter."));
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
		Calls calls = new Calls(caseId, raw, "c");
		calls.pushSeeded(seed, "scenario start");
		for (Step step : steps) {
			calls.draw(step, null);
		}
		calls.pop("scenario end");
		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("note", "Positive bound: values stay in [0,bound); continuation values depend on the rejection-sampling consume count.");
		addCase(caseId,
				"Random.Int(bound) for bound " + bound + " including non-power-of-two bounds (RNG-03).",
				programs(ReferenceJsonWriter.ordered("scenario", calls.log.callsJson())),
				expected(calls, assertions),
				"exact match of every recorded value",
				List.of("Rejection-sampling draw counts are not exposed by the public API; they are covered implicitly by the continuation values.",
						"See rng.int-max.rejection-1073741825 for a case that also documents the observed retry count for a large bound."));
	}

	/**
	 * RNG-03 evidence for a large non-power-of-two bound that actually rejects on the fixed seed.
	 *
	 * Draw counts are derived only from public values: a second program of plain Int() calls records
	 * next(32) at consecutive states, and next(31) = next(32) >>> 1 at the same state. Matching the
	 * returned bound value against x % bound walks the attempts, and the plain Int() continuation
	 * after the bound calls cross-checks the derived alignment.
	 */
	private void addLargeBoundRejectionCase() {
		String caseId = "rng.int-max.rejection-" + LARGE_BOUND;
		Calls scenario = new Calls(caseId, raw, "s");
		scenario.pushSeeded(LARGE_BOUND_SEED, "scenario start");
		List<Map<String, Object>> boundResults = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			boundResults.add(scenario.draw(new Step("IntMax", LARGE_BOUND), "bound draw " + (i + 1)));
		}
		List<Map<String, Object>> continuation = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			continuation.add(scenario.draw(new Step("Int"), "continuation Int() " + (i + 1)));
		}
		scenario.draw(new Step("IntMax", 97), "mixed continuation bound 97");
		scenario.draw(new Step("Long"), "mixed continuation long");
		scenario.draw(new Step("Float"), "mixed continuation float");
		scenario.pop("scenario end");

		Calls probe = new Calls(caseId, raw, "p");
		probe.pushSeeded(LARGE_BOUND_SEED, "probe start");
		List<Integer> probeValues = new ArrayList<>();
		for (int i = 0; i < 12; i++) {
			probeValues.add(intValue(probe.draw(new Step("Int"), "probe next(32) #" + (i + 1))));
		}
		probe.pop("probe end");

		int cursor = 0;
		List<Object> drawsPerCall = new ArrayList<>();
		List<Object> attemptValues = new ArrayList<>();
		for (int i = 0; i < boundResults.size(); i++) {
			int returned = intValue(boundResults.get(i));
			int matched = -1;
			for (int k = 1; cursor + k <= probeValues.size(); k++) {
				if (probeMod(probeValues.get(cursor + k - 1), LARGE_BOUND) == returned) {
					matched = k;
					break;
				}
			}
			if (matched < 0) {
				throw new IllegalStateException("Could not align " + caseId + " bound draw " + (i + 1)
						+ " with the plain Int() probe program");
			}
			drawsPerCall.add(matched);
			attemptValues.add(probeMod(probeValues.get(cursor), LARGE_BOUND));
			cursor += matched;
		}

		boolean continuationAligned = true;
		for (int i = 0; i < continuation.size(); i++) {
			if (cursor + i >= probeValues.size() || intValue(continuation.get(i)) != probeValues.get(cursor + i)) {
				continuationAligned = false;
			}
		}
		if (!continuationAligned) {
			throw new IllegalStateException("Derived draw counts for " + caseId + " do not align with the recorded continuation");
		}

		boolean anyRejection = false;
		for (Object draws : drawsPerCall) {
			if (((Integer) draws) > 1) {
				anyRejection = true;
			}
		}

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("firstDrawUnderlyingNext31Draws", drawsPerCall.get(0));
		assertions.put("perCallUnderlyingNext31Draws", drawsPerCall);
		assertions.put("rejectionOccurredOnFixedSeed", anyRejection);
		assertions.put("singleAttemptModuloValueForFirstCall", attemptValues.get(0));
		assertions.put("singleAttemptModuloWouldDiffer", !Integer.valueOf(intValue(boundResults.get(0))).equals(attemptValues.get(0)));
		assertions.put("continuationAlignsWithProbeAtDerivedOffset", continuationAligned);
		assertions.put("derivation", "next(31) = next(32) >>> 1 at the same generator state; each rejected attempt consumes one extra state, so the returned value is matched against x_j % bound and the offset is cross-checked against the following plain Int() values.");
		assertions.put("distinguishesWrongSingleModuloImpl", "A single-modulo implementation would return singleAttemptModuloValueForFirstCall, which differs from the recorded first draw.");

		addCase(caseId,
				"Large non-power-of-two bound 2^30+1 whose first draw on the fixed seed is rejected and retried (RNG-03 rejection path).",
				programs(ReferenceJsonWriter.ordered(
						"scenario", scenario.log.callsJson(),
						"streamProbe", probe.log.callsJson())),
				expectedWithExtra(scenario, probe, null, assertions),
				"exact match of every bound draw, of the mixed continuation, and of the derived draw-count observations; the probe program must also match exactly",
				List.of("The upstream API does not expose how many attempts nextInt(bound) used; the counts above are derived from the recorded probe program and cross-checked against the continuation, and are labelled as observations rather than expected API output.",
						"This case does not change visibility or copy nextInt(int); it only calls public Random.Int(int) and Random.Int()."));
	}

	private void addNonPositiveBoundCase(int bound) {
		long seed = 0L;
		List<Step> continuation = List.of(
				new Step("IntMax", 3),
				new Step("Long"),
				new Step("Float"),
				new Step("Int"));

		String caseId = "rng.int-max.non-positive." + bound;
		Calls baseline = new Calls(caseId, raw, "b");
		baseline.pushSeeded(seed, "baseline start");
		List<Map<String, Object>> baselineDraws = new ArrayList<>();
		for (Step step : continuation) {
			baselineDraws.add(baseline.draw(step, null));
		}
		baseline.pop("baseline end");

		Calls scenario = new Calls(caseId, raw, "s");
		scenario.pushSeeded(seed, "scenario start");
		Map<String, Object> returned = scenario.draw(new Step("IntMax", bound), "non-positive bound call");
		List<Map<String, Object>> scenarioDraws = new ArrayList<>();
		for (Step step : continuation) {
			scenarioDraws.add(scenario.draw(step, null));
		}
		scenario.pop("scenario end");

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("returnsZero", intValue(returned) == 0);
		assertions.put("consumedNothing", sameValues(scenarioDraws, baselineDraws));
		assertions.put("comparison", "scenario calls after the bound call must equal the baseline calls with the same arguments");

		addCase(caseId,
				"Random.Int(max) with max<=0 returns 0 and consumes no random value (RNG-04).",
				programs(ReferenceJsonWriter.ordered(
						"scenario", scenario.log.callsJson(),
						"baseline", baseline.log.callsJson())),
				expectedWithExtra(scenario, baseline, null, assertions),
				"returned value must be 0 and the scenario continuation must equal the same-seed baseline program without the call",
				List.of("Equality with the baseline program is the only observable proof that no value was consumed.",
						"bound Integer.MIN_VALUE is included because Int(max<=0) short-circuits before the subtraction in Int(min,max)."));
	}

	private void addScopedParentChildCase() {
		long parentSeed = 1000L;
		long childSeed = 2000L;
		String caseId = "rng.scoped.parent-child";

		Calls scenario = new Calls(caseId, raw, "s");
		scenario.pushSeeded(parentSeed, "parent push");
		List<Object> parentBefore = new ArrayList<>();
		for (int i = 0; i < 4; i++) {
			parentBefore.add(scenario.draw(new Step("IntMax", 100), "parentBeforePush[" + i + "]"));
		}
		scenario.pushSeeded(childSeed, "child push");
		List<Object> child = new ArrayList<>();
		for (int i = 0; i < 4; i++) {
			child.add(scenario.draw(new Step("IntMax", 100), "child[" + i + "]"));
		}
		scenario.pop("child pop");
		List<Object> parentAfter = new ArrayList<>();
		for (int i = 0; i < 4; i++) {
			parentAfter.add(scenario.draw(new Step("IntMax", 100), "parentAfterPop[" + i + "]"));
		}
		scenario.pop("parent pop");

		Calls baseline = new Calls(caseId, raw, "b");
		baseline.pushSeeded(parentSeed, "baseline parent push");
		List<Object> parentOnly = new ArrayList<>();
		for (int i = 0; i < 8; i++) {
			parentOnly.add(baseline.draw(new Step("IntMax", 100), "parentOnly[" + i + "]"));
		}
		baseline.pop("baseline parent pop");

		List<Object> parentWithChild = new ArrayList<>(parentBefore);
		parentWithChild.addAll(parentAfter);

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("parentBeforePushCalls", 4);
		assertions.put("childCalls", 4);
		assertions.put("parentAfterPopCalls", 4);
		assertions.put("parentResumesAsBaseline", sameValues(parentWithChild, parentOnly));
		assertions.put("childDiffersFromParentBaseline", !sameValues(child, parentOnly.subList(0, 4)));

		addCase(caseId,
				"Parent sample -> push child seed -> child draws -> pop -> parent continues (RNG-07).",
				programs(ReferenceJsonWriter.ordered(
						"scenario", scenario.log.callsJson(),
						"baseline", baseline.log.callsJson())),
				expectedWithExtra(scenario, baseline, null, assertions),
				"the parent sequence with a nested child scope must equal the same-seed parent-only baseline program; the child scope must use its own seed",
				List.of("Stack size is not exposed by the public API; resume equality is the observable proof that no leakage occurred."));
	}

	private void addScopedNestedCase() {
		long rootSeed = 7L;
		long midSeed = 11L;
		long leafSeed = 13L;
		String caseId = "rng.scoped.nested-two-levels";

		Calls scenario = new Calls(caseId, raw, "s");
		scenario.pushSeeded(rootSeed, "root push");
		List<Object> root1 = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			root1.add(scenario.draw(new Step("IntMax", 100), "root1[" + i + "]"));
		}
		scenario.pushSeeded(midSeed, "mid push");
		List<Object> mid1 = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			mid1.add(scenario.draw(new Step("IntMax", 100), "mid1[" + i + "]"));
		}
		scenario.pushSeeded(leafSeed, "leaf push");
		List<Object> leaf = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			leaf.add(scenario.draw(new Step("IntMax", 100), "leaf[" + i + "]"));
		}
		scenario.pop("leaf pop");
		List<Object> mid2 = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			mid2.add(scenario.draw(new Step("IntMax", 100), "mid2[" + i + "]"));
		}
		scenario.pop("mid pop");
		List<Object> root2 = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			root2.add(scenario.draw(new Step("IntMax", 100), "root2[" + i + "]"));
		}
		scenario.pop("root pop");

		Calls rootBaseline = new Calls(caseId, raw, "r");
		rootBaseline.pushSeeded(rootSeed, "root baseline push");
		List<Object> rootOnly = new ArrayList<>();
		for (int i = 0; i < 6; i++) {
			rootOnly.add(rootBaseline.draw(new Step("IntMax", 100), "rootOnly[" + i + "]"));
		}
		rootBaseline.pop("root baseline pop");

		Calls midBaseline = new Calls(caseId, raw, "m");
		midBaseline.pushSeeded(midSeed, "mid baseline push");
		List<Object> midOnly = new ArrayList<>();
		for (int i = 0; i < 6; i++) {
			midOnly.add(midBaseline.draw(new Step("IntMax", 100), "midOnly[" + i + "]"));
		}
		midBaseline.pop("mid baseline pop");

		List<Object> rootWithNesting = new ArrayList<>(root1);
		rootWithNesting.addAll(root2);
		List<Object> midWithLeaf = new ArrayList<>(mid1);
		midWithLeaf.addAll(mid2);

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("drawsPerLevel", 3);
		assertions.put("rootResumesAsBaseline", sameValues(rootWithNesting, rootOnly));
		assertions.put("midResumesAsBaseline", sameValues(midWithLeaf, midOnly));

		addCase(caseId,
				"Two nested scoped generators: root -> mid -> leaf, pop leaf, continue mid, pop mid, continue root (RNG-07).",
				programs(ReferenceJsonWriter.ordered(
						"scenario", scenario.log.callsJson(),
						"baselineRoot", rootBaseline.log.callsJson(),
						"baselineMid", midBaseline.log.callsJson())),
				expectedWithExtra(scenario, rootBaseline, midBaseline, assertions),
				"each level must resume exactly as its own no-nesting baseline program; no level may advance another level's stream",
				List.of("Pop on an already single-generator stack is covered separately by rng.scoped.pop-last-guard."));
	}

	/** Exercises the no-argument pushGenerator() overload with a non-deterministic child scope. */
	private void addScopedUnseededChildCase() {
		long parentSeed = 1000L;
		String caseId = "rng.scoped.unseeded-child";

		Calls scenario = new Calls(caseId, raw, "s");
		scenario.pushSeeded(parentSeed, "parent push");
		List<Object> parentBefore = new ArrayList<>();
		for (int i = 0; i < 2; i++) {
			parentBefore.add(scenario.draw(new Step("IntMax", 100), "parentBeforeUnseededPush[" + i + "]"));
		}
		scenario.pushUnseeded("unseeded child push");
		scenario.drawUnseeded(new Step("IntMax", 100), "unseeded child Int(100)");
		scenario.drawUnseeded(new Step("Float"), "unseeded child Float()");
		scenario.drawUnseeded(new Step("Long"), "unseeded child Long()");
		scenario.pop("unseeded child pop");
		List<Object> parentAfter = new ArrayList<>();
		for (int i = 0; i < 2; i++) {
			parentAfter.add(scenario.draw(new Step("IntMax", 100), "parentAfterUnseededPop[" + i + "]"));
		}
		scenario.pop("parent pop");

		Calls baseline = new Calls(caseId, raw, "b");
		baseline.pushSeeded(parentSeed, "baseline parent push");
		List<Object> parentOnly = new ArrayList<>();
		for (int i = 0; i < 4; i++) {
			parentOnly.add(baseline.draw(new Step("IntMax", 100), "parentOnly[" + i + "]"));
		}
		baseline.pop("baseline parent pop");

		List<Object> parentWithChild = new ArrayList<>(parentBefore);
		parentWithChild.addAll(parentAfter);

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("unseededChildDraws", 3);
		assertions.put("parentResumesAsBaseline", sameValues(parentWithChild, parentOnly));
		assertions.put("note", "The unseeded child values are non-deterministic in upstream and are recorded as structural properties only; the frozen fact is that the seeded parent stream is unaffected by the unseeded scope.");

		addCase(caseId,
				"pushGenerator() with no seed: an unseeded child scope must not advance the seeded parent generator and must be poppable (RNG-07, S17 stack).",
				programs(ReferenceJsonWriter.ordered(
						"scenario", scenario.log.callsJson(),
						"baseline", baseline.log.callsJson())),
				expectedWithExtra(scenario, baseline, null, assertions),
				"parent sequence with an unseeded child scope must equal the same-seed parent-only baseline; unseeded values must be marked nondeterministic and not frozen",
				List.of("pushGenerator() values cannot be golden data; only the isolation property is frozen."));
	}

	private void addScopedPopLastGuardCase() {
		String caseId = "rng.scoped.pop-last-guard";
		Calls calls = new Calls(caseId, raw, "c");
		calls.reset("clear to a single unseeded base generator");
		calls.pop("refused pop on the last generator");
		List<Throwable> reported = Game.drainReportedExceptions();

		Map<String, Object> observed = ReferenceJsonWriter.obj();
		float value = Random.Float();
		observed.put("inUnitInterval", value >= 0f && value < 1f);
		Map<String, Object> nondeterministic = CallLog.nondeterministic(
				"value from the unseeded base generator; only the interval property is frozen", observed);
		calls.log.record(API + ".Float()", List.of(), nondeterministic, "base generator still usable");

		calls.pushSeeded(99L, "seeded scenario after the refused pop");
		calls.draw(new Step("IntMax", 50), null);
		calls.draw(new Step("Long"), null);
		calls.draw(new Step("Float"), null);
		calls.pop("seeded scenario end");

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("reportedExceptionCount", reported.size());
		assertions.put("reportedExceptionType", reported.isEmpty() ? null : reported.get(0).getClass().getName());
		assertions.put("reportedExceptionMessage", reported.isEmpty() ? null : reported.get(0).getMessage());
		assertions.put("reportedExceptionAfterCallId", "c2");
		assertions.put("baseGeneratorStillUsable", value >= 0f && value < 1f);
		assertions.put("note", "The reported exception is recorded by the diagnostic Game stub recorder, which is the only adaptation in this group.");

		addCase(caseId,
				"popGenerator() must not remove the unseeded base generator; upstream reports a RuntimeException instead (RNG-07 error path).",
				programs(ReferenceJsonWriter.ordered("scenario", calls.log.callsJson())),
				expected(calls, assertions),
				"one reported exception with the upstream message, the base generator remains usable, and a later seeded program is reproducible",
				List.of("The reported exception comes from the diagnostic recorder, not from an Android dialog.",
						"The unseeded base generator value itself is non-deterministic and is recorded only as an interval property."));
	}

	private void addBaseGeneratorIsolationCase() {
		long seed = 424242L;
		String caseId = "rng.base-generator-isolation";

		Calls scenario = new Calls(caseId, raw, "s");
		scenario.pushSeeded(seed, "scenario start");
		List<Object> before = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			before.add(scenario.draw(new Step("IntMax", 100), "beforeUnseededCalls[" + i + "]"));
		}
		scenario.drawUnseeded(new Step("FloatFalse"), "unseeded Float(false)");
		scenario.drawUnseeded(new Step("IntFalse"), "unseeded Int(false)");
		scenario.drawUnseeded(new Step("LongFalse"), "unseeded Long(false)");
		scenario.drawUnseeded(new Step("IntMaxFalse", 17), "unseeded Int(17,false)");
		List<Object> after = new ArrayList<>();
		for (int i = 0; i < 3; i++) {
			after.add(scenario.draw(new Step("IntMax", 100), "afterUnseededCalls[" + i + "]"));
		}
		scenario.pop("scenario end");

		Calls baseline = new Calls(caseId, raw, "b");
		baseline.pushSeeded(seed, "baseline start");
		List<Object> baselineTop = new ArrayList<>();
		for (int i = 0; i < 6; i++) {
			baselineTop.add(baseline.draw(new Step("IntMax", 100), "baselineTop[" + i + "]"));
		}
		baseline.pop("baseline end");

		List<Object> topSequence = new ArrayList<>(before);
		topSequence.addAll(after);

		Map<String, Object> assertions = ReferenceJsonWriter.obj();
		assertions.put("unseededCalls", 4);
		assertions.put("topSequenceUnchanged", sameValues(topSequence, baselineTop));
		assertions.put("note", "Float(false)/Int(false)/Long(false)/Int(max,false) read generators.peekLast(), so the seeded top generator must be unaffected.");

		addCase(caseId,
				"Float(false)/Int(false)/Long(false)/Int(max,false) consume the unseeded base generator only and must not advance the seeded top generator (S17 stack isolation).",
				programs(ReferenceJsonWriter.ordered(
						"scenario", scenario.log.callsJson(),
						"baseline", baseline.log.callsJson())),
				expectedWithExtra(scenario, baseline, null, assertions),
				"the seeded top-generator sequence must equal the same-seed baseline program; unseeded values must be marked nondeterministic",
				List.of("Base-generator values are non-deterministic in upstream, so this group never freezes them as golden data.",
						"Only the isolation property is frozen, which the upstream source guarantees via generators.peekLast()."));
	}

	// ---------------------------------------------------------------- helpers

	/** One upstream call with its literal arguments. */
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

		String api() {
			return switch (op) {
				case "Int" -> API + ".Int()";
				case "IntFalse" -> API + ".Int(boolean)";
				case "IntMax" -> API + ".Int(int)";
				case "IntMaxFalse" -> API + ".Int(int,boolean)";
				case "IntMinMax" -> API + ".Int(int,int)";
				case "IntRange" -> API + ".IntRange(int,int)";
				case "NormalIntRange" -> API + ".NormalIntRange(int,int)";
				case "Long" -> API + ".Long()";
				case "LongFalse" -> API + ".Long(boolean)";
				case "Float" -> API + ".Float()";
				case "FloatFalse" -> API + ".Float(boolean)";
				case "FloatMax" -> API + ".Float(float)";
				case "FloatRange" -> API + ".Float(float,float)";
				case "NormalFloat" -> API + ".NormalFloat(float,float)";
				default -> throw new IllegalArgumentException("Unsupported RNG step: " + op);
			};
		}

		List<Object> args() {
			return switch (op) {
				case "Int", "Long", "Float" -> List.of();
				case "IntFalse", "LongFalse", "FloatFalse" -> List.of(false);
				case "IntMax" -> List.of(a);
				case "IntMaxFalse" -> List.of(a, false);
				case "IntMinMax", "IntRange", "NormalIntRange" -> List.of(a, b);
				case "FloatMax" -> List.of(ReferenceJsonWriter.floatValue((float) a));
				case "FloatRange", "NormalFloat" ->
						List.of(ReferenceJsonWriter.floatValue((float) a), ReferenceJsonWriter.floatValue((float) b));
				default -> throw new IllegalArgumentException("Unsupported RNG step: " + op);
			};
		}

		boolean hasBounds() {
			return switch (op) {
				case "IntMax", "IntMaxFalse", "IntMinMax", "IntRange", "NormalIntRange",
						"Float", "FloatMax", "FloatRange", "NormalFloat" -> true;
				default -> false;
			};
		}

		boolean withinBounds(Object raw) {
			return switch (op) {
				case "IntMax", "IntMaxFalse" -> {
					int v = (Integer) raw;
					yield v >= 0 && v < a;
				}
				case "IntMinMax" -> {
					int v = (Integer) raw;
					yield v >= a && v < b;
				}
				case "IntRange", "NormalIntRange" -> {
					int v = (Integer) raw;
					yield v >= a && v <= b;
				}
				case "Float" -> {
					float v = (Float) raw;
					yield v >= 0f && v < 1f;
				}
				case "FloatMax" -> {
					float v = (Float) raw;
					yield v >= 0f && v < (float) a;
				}
				case "FloatRange", "NormalFloat" -> {
					float v = (Float) raw;
					yield v >= (float) a && v < (float) b;
				}
				default -> true;
			};
		}

		Object apply(boolean useStack) {
			return switch (op) {
				case "Int" -> Random.Int();
				case "IntFalse" -> Random.Int(false);
				case "IntMax" -> Random.Int(a);
				case "IntMaxFalse" -> Random.Int(a, false);
				case "IntMinMax" -> Random.Int(a, b);
				case "IntRange" -> Random.IntRange(a, b);
				case "NormalIntRange" -> Random.NormalIntRange(a, b);
				case "Long" -> Random.Long();
				case "LongFalse" -> Random.Long(false);
				case "Float" -> Random.Float();
				case "FloatFalse" -> Random.Float(false);
				case "FloatMax" -> Random.Float((float) a);
				case "FloatRange" -> Random.Float((float) a, (float) b);
				case "NormalFloat" -> Random.NormalFloat((float) a, (float) b);
				default -> throw new IllegalArgumentException("Unsupported RNG step: " + op);
			};
		}

		/** Lossless JSON form of a returned value. */
		Object jsonValue(Object raw) {
			if (raw instanceof Long l) {
				return ReferenceJsonWriter.longValue(l);
			}
			if (raw instanceof Float f) {
				return ReferenceJsonWriter.floatValue(f);
			}
			return raw;
		}
	}

	/** Records an explicit program against the real upstream Random. */
	private static final class Calls {
		final CallLog log;

		Calls(String caseId, RawLog raw, String prefix) {
			this.log = new CallLog(caseId, raw, prefix);
		}

		void pushSeeded(long seed, String label) {
			log.record(API + ".pushGenerator(long)",
					List.of(ReferenceJsonWriter.longValue(seed)), CallLog.VOID, label);
			Random.pushGenerator(seed);
		}

		void pushUnseeded(String label) {
			log.record(API + ".pushGenerator()", List.of(), CallLog.VOID, label);
			Random.pushGenerator();
		}

		void pop(String label) {
			log.record(API + ".popGenerator()", List.of(), CallLog.VOID, label);
			Random.popGenerator();
		}

		void reset(String label) {
			log.record(API + ".resetGenerators()", List.of(), CallLog.VOID, label);
			Random.resetGenerators();
		}

		Map<String, Object> draw(Step step, String label) {
			Object raw = step.apply(true);
			Map<String, Object> extra = null;
			if (step.hasBounds()) {
				extra = ReferenceJsonWriter.obj();
				extra.put("withinBounds", step.withinBounds(raw));
			}
			@SuppressWarnings("unchecked")
			Map<String, Object> record =
					(Map<String, Object>) log.record(step.api(), step.args(), step.jsonValue(raw), label, extra);
			return record;
		}

		/** Draws from the unseeded base generator: the value itself is never frozen. */
		void drawUnseeded(Step step, String label) {
			Object raw = step.apply(false);
			Map<String, Object> observed = ReferenceJsonWriter.obj();
			if (step.hasBounds()) {
				observed.put("withinBounds", step.withinBounds(raw));
			}
			Map<String, Object> value = CallLog.nondeterministic(
					"unseeded generator selected by the recorded API and scope; the value is not frozen", observed);
			log.record(step.api(), step.args(), value, label);
		}
	}

	/** next(31) recovered from a plain Int() (next(32)) value at the same generator state. */
	private static int probeNext31(int next32) {
		return next32 >>> 1;
	}

	private static int probeMod(int next32, int bound) {
		return probeNext31(next32) % bound;
	}

	@SuppressWarnings("unchecked")
	private static int intValue(Object resultRecord) {
		Object value = ((Map<String, Object>) resultRecord).get("value");
		return (Integer) value;
	}

	private static Map<String, Object> programs(Map<String, Object> programs) {
		Map<String, Object> input = ReferenceJsonWriter.obj();
		input.put("programFormat", "see group.programFormat");
		input.put("programs", programs);
		return input;
	}

	private static Map<String, Object> expected(Calls scenario, Map<String, Object> assertions) {
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("results", scenario.log.resultsJson());
		expected.put("assertions", assertions);
		return expected;
	}

	private static Map<String, Object> expectedWithExtra(Calls scenario, Calls extraA, Calls extraB,
			Map<String, Object> assertions) {
		List<Object> results = new ArrayList<>(scenario.log.resultsJson());
		results.addAll(extraA.log.resultsJson());
		if (extraB != null) {
			results.addAll(extraB.log.resultsJson());
		}
		Map<String, Object> expected = ReferenceJsonWriter.obj();
		expected.put("results", results);
		expected.put("assertions", assertions);
		return expected;
	}

	/**
	 * Compares two lists of result records by returned value (and value properties only). Call ids
	 * and program labels deliberately differ between a scenario and its baseline program.
	 */
	private static boolean sameValues(List<?> a, List<?> b) {
		if (a.size() != b.size()) {
			return false;
		}
		for (int i = 0; i < a.size(); i++) {
			if (!comparableValue(a.get(i)).equals(comparableValue(b.get(i)))) {
				return false;
			}
		}
		return true;
	}

	@SuppressWarnings("unchecked")
	private static Object comparableValue(Object resultRecord) {
		Map<String, Object> record = (Map<String, Object>) resultRecord;
		Map<String, Object> comparable = ReferenceJsonWriter.obj();
		comparable.put("returns", record.containsKey("returns") ? record.get("returns") : null);
		comparable.put("value", record.get("value"));
		comparable.put("withinBounds", record.get("withinBounds"));
		return comparable;
	}

	private static String seedLabel(long seed) {
		return switch ((int) Long.signum(seed)) {
			case -1 -> "neg-" + Long.toString(seed).substring(1);
			case 0 -> "0";
			default -> Long.toString(seed);
		};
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
}
