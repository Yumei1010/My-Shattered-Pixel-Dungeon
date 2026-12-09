package com.myshatteredpixeldungeon.reference;

/**
 * Line-oriented raw execution log for one reference group.
 *
 * Every line is emitted from the value that the verbatim upstream code actually returned,
 * so raw.txt stays byte-stable between two runs of the same deterministic scenario.
 * Non-deterministic observations are logged as structural booleans, never as values.
 */
final class RawLog {

	private final String group;
	private final StringBuilder lines = new StringBuilder(16384);

	RawLog(String group) {
		this.group = group;
		line("generator", "com.myshatteredpixeldungeon.reference.UpstreamReferenceRunner --group " + group);
		line("baseline", "commit " + ReferenceJsonWriter.UPSTREAM_COMMIT + " version " + ReferenceJsonWriter.UPSTREAM_VERSION);
	}

	void line(String caseId, String text) {
		lines.append(caseId).append(" | ").append(text).append('\n');
	}

	void note(String text) {
		lines.append("# ").append(text).append('\n');
	}

	/**
	 * Formats one observed value without losing precision: ints in decimal,
	 * longs as decimal plus 16-char hex, floats as 8-char IEEE-754 raw hex plus text.
	 */
	static String formatValue(Object value) {
		if (value instanceof Integer || value instanceof Boolean || value instanceof String) {
			return value.toString();
		}
		if (value instanceof java.util.Map<?, ?> map) {
			if (Boolean.TRUE.equals(map.get("nondeterministic"))) {
				Object within = map.get("withinBounds");
				Object interval = map.get("inUnitInterval");
				StringBuilder sb = new StringBuilder("not-recorded");
				if (within != null) {
					sb.append(" withinBounds=").append(within);
				}
				if (interval != null) {
					sb.append(" inUnitInterval=").append(interval);
				}
				return sb.toString();
			}
			Object dec = map.get("dec");
			Object hex = map.get("hex64");
			if (dec != null && hex != null) {
				return dec + " 0x" + hex;
			}
			Object bits = map.get("bitsHex32");
			Object text = map.get("text");
			if (bits != null && text != null) {
				return text + " 0x" + bits;
			}
		}
		throw new IllegalArgumentException("Unsupported raw value type: " + value);
	}

	String text() {
		return lines.toString();
	}
}
