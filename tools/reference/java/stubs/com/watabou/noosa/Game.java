package com.watabou.noosa;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

/**
 * Minimal diagnostic-only stub for compiling verbatim upstream com.watabou.utils.Random
 * without pulling in Noosa/libGDX runtime dependencies.
 *
 * Scope & limitation:
 * - Only implements reportException(Throwable) as called by Random.popGenerator().
 * - Contains zero RNG, pathfinding, FOV, or gameplay logic.
 * - Captures reported exceptions in memory so the reference harness can observe and reset them.
 */
public final class Game {

	private static final List<Throwable> REPORTED_EXCEPTIONS = new ArrayList<>();

	private Game() {
	}

	public static synchronized void reportException(Throwable tr) {
		if (tr != null) {
			REPORTED_EXCEPTIONS.add(tr);
		}
	}

	public static synchronized List<Throwable> drainReportedExceptions() {
		if (REPORTED_EXCEPTIONS.isEmpty()) {
			return Collections.emptyList();
		}
		List<Throwable> copy = new ArrayList<>(REPORTED_EXCEPTIONS);
		REPORTED_EXCEPTIONS.clear();
		return copy;
	}

	public static synchronized void clearReportedExceptions() {
		REPORTED_EXCEPTIONS.clear();
	}
}
