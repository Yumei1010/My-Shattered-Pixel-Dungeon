package com.myshatteredpixeldungeon.reference;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;

/**
 * Records one explicit, replayable program of public upstream calls.
 *
 * Input side: one record per call (callId + exact API signature + literal arguments + label).
 * Expected side: one record per call with what the upstream code returned.
 * Both sides are produced by the same execution, so a reader can replay a fixture from
 * {@code input} alone and compare against {@code expected} without any hidden step table.
 */
final class CallLog {

	/** Marker for upstream APIs that return void. */
	static final Object VOID = new Object() {
		@Override
		public String toString() {
			return "void";
		}
	};

	private final String caseId;
	private final RawLog raw;
	private final String prefix;
	private final List<Object> calls = new ArrayList<>();
	private final List<Object> results = new ArrayList<>();
	private int nextCall = 1;

	CallLog(String caseId, RawLog raw) {
		this(caseId, raw, "c");
	}

	CallLog(String caseId, RawLog raw, String prefix) {
		this.caseId = caseId;
		this.raw = raw;
		this.prefix = prefix;
	}

	Object record(String api, List<Object> args, Object value, String label) {
		return record(api, args, value, label, null);
	}

	Object record(String api, List<Object> args, Object value, String label, Map<String, Object> extra) {
		return record(api, args, value, label, extra, null, null);
	}

	Object record(String api, List<Object> args, Object value, String label, Map<String, Object> extra,
			Map<String, Object> callExtra) {
		return record(api, args, value, label, extra, callExtra, null);
	}

	/**
	 * Records one call with additional call-side fields (map id, from/to, ...) and an explicit raw
	 * summary for structured results that {@link RawLog} cannot format on its own.
	 *
	 * @return the result record, so callers can collect exactly the records they compare later
	 */
	Object record(String api, List<Object> args, Object value, String label, Map<String, Object> extra,
			Map<String, Object> callExtra, String rawSummary) {
		String callId = prefix + nextCall;
		nextCall++;

		Map<String, Object> call = ReferenceJsonWriter.obj();
		call.put("callId", callId);
		call.put("api", api);
		call.put("args", args);
		if (callExtra != null) {
			call.putAll(callExtra);
		}
		if (label != null) {
			call.put("label", label);
		}
		calls.add(call);

		Map<String, Object> result = ReferenceJsonWriter.obj();
		result.put("callId", callId);
		if (value == VOID) {
			result.put("returns", "void");
		} else {
			result.put("value", value);
		}
		if (extra != null) {
			result.putAll(extra);
		}
		results.add(result);

		String rawText = rawSummary != null ? rawSummary
				: (value == VOID ? "void" : RawLog.formatValue(value));
		raw.line(caseId, callId + (label == null ? "" : " [" + label + "]") + " api=" + api + " args="
				+ describeArgs(args) + " -> " + rawText);
		return result;
	}

	List<Object> callsJson() {
		return calls;
	}

	List<Object> resultsJson() {
		return results;
	}

	/**
	 * Builds the "value was deliberately not recorded" expected record for calls on the unseeded
	 * base generator, whose values are non-deterministic in upstream.
	 */
	static Map<String, Object> nondeterministic(String note, Map<String, Object> observedProperty) {
		Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("nondeterministic", true);
		m.put("recorded", false);
		m.put("note", note);
		if (observedProperty != null) {
			m.putAll(observedProperty);
		}
		return m;
	}

	private static String describeArgs(List<Object> args) {
		if (args.isEmpty()) {
			return "[]";
		}
		StringBuilder sb = new StringBuilder("[");
		for (int i = 0; i < args.size(); i++) {
			if (i > 0) {
				sb.append(", ");
			}
			Object arg = args.get(i);
			if (arg instanceof java.util.Map<?, ?> || arg instanceof Boolean) {
				sb.append(RawLog.formatValue(arg));
			} else {
				sb.append(arg);
			}
		}
		sb.append(']');
		return sb.toString();
	}
}
