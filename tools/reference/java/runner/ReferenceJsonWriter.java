package com.myshatteredpixeldungeon.reference;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

/**
 * Deterministic, dependency-free UTF-8 LF JSON writer and lossless value formatters
 * for R-001 upstream reference fixtures.
 */
public final class ReferenceJsonWriter {

	public static final String UPSTREAM_REPO = "https://github.com/00-Evan/shattered-pixel-dungeon";
	public static final String UPSTREAM_COMMIT = "0fbf411d7e785c4cd99e2459d5361e2c534d65f6";
	public static final String UPSTREAM_VERSION = "4.0.3";
	public static final int UPSTREAM_VERSION_CODE = 932;

	public static final String RANDOM_PATH = "SPD-classes/src/main/java/com/watabou/utils/Random.java";
	public static final String RANDOM_BLOB = "38c1fe541f00b77376cf5492a84972a80b11338a";

	public static final String PATHFINDER_PATH = "SPD-classes/src/main/java/com/watabou/utils/PathFinder.java";
	public static final String PATHFINDER_BLOB = "20a2045ad2f93206da709e2e72f08e902783440c";

	public static final String BARRAY_PATH = "SPD-classes/src/main/java/com/watabou/utils/BArray.java";
	public static final String BARRAY_BLOB = "3ca2d4b70d7da354176884e305218836f871c268";

	public static final String SHADOWCASTER_PATH = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/mechanics/ShadowCaster.java";
	public static final String SHADOWCASTER_BLOB = "ad82a88169f8e3da337cf505ab737e51baa6bad5";

	public static final String DUNGEON_PATH = "core/src/main/java/com/shatteredpixel/shatteredpixeldungeon/Dungeon.java";
	public static final String DUNGEON_BLOB = "1c025059ec848fbd0ea2e6da344c870b7045afca";

	private ReferenceJsonWriter() {
	}

	public static Map<String, Object> obj() {
		return new LinkedHashMap<>();
	}

	public static List<Object> arr(Object... items) {
		List<Object> list = new ArrayList<>(items.length);
		for (Object item : items) {
			list.add(item);
		}
		return list;
	}

	public static List<Object> intArray(int[] values) {
		List<Object> list = new ArrayList<>(values.length);
		for (int v : values) {
			list.add(v);
		}
		return list;
	}

	public static Map<String, Object> baselineHeader() {
		Map<String, Object> b = obj();
		b.put("repository", UPSTREAM_REPO);
		b.put("commit", UPSTREAM_COMMIT);
		b.put("version", UPSTREAM_VERSION);
		b.put("versionCode", UPSTREAM_VERSION_CODE);
		return b;
	}

	public static Map<String, Object> sourceRef(String path, String gitBlob, String usage, String symbols) {
		Map<String, Object> s = obj();
		s.put("commit", UPSTREAM_COMMIT);
		s.put("path", path);
		s.put("gitBlob", gitBlob);
		s.put("usage", usage);
		s.put("symbols", symbols);
		return s;
	}

	/**
	 * Lossless 64-bit signed long encoding: exact decimal string + fixed-width 16-char uppercase hex.
	 */
	public static Map<String, Object> longValue(long value) {
		Map<String, Object> m = obj();
		m.put("dec", Long.toString(value));
		m.put("hex64", String.format(Locale.ROOT, "%016X", value));
		return m;
	}

	public static String longHex(long value) {
		return String.format(Locale.ROOT, "%016X", value);
	}

	/**
	 * Lossless 32-bit IEEE-754 float encoding: exact 8-char uppercase hex bits + Java Float.toString().
	 */
	public static Map<String, Object> floatValue(float value) {
		int bits = Float.floatToRawIntBits(value);
		Map<String, Object> m = obj();
		m.put("bitsHex32", String.format(Locale.ROOT, "%08X", bits));
		m.put("text", Float.toString(value));
		return m;
	}

	public static String floatHex(float value) {
		return String.format(Locale.ROOT, "%08X", Float.floatToRawIntBits(value));
	}

	public static List<Object> strArray(List<String> values) {
		List<Object> list = new ArrayList<>(values.size());
		list.addAll(values);
		return list;
	}

	/**
	 * Insertion-ordered key/value map. Never use Map.of for fixture data: its iteration order is
	 * unspecified and randomized per JVM, which would break byte-stable regeneration.
	 */
	public static Map<String, Object> ordered(Object... keyValues) {
		if (keyValues.length % 2 != 0) {
			throw new IllegalArgumentException("ordered() needs an even number of arguments");
		}
		Map<String, Object> m = obj();
		for (int i = 0; i < keyValues.length; i += 2) {
			m.put((String) keyValues[i], keyValues[i + 1]);
		}
		return m;
	}

	public static Map<String, Object> groupHeader(String group) {
		Map<String, Object> doc = obj();
		doc.put("schemaVersion", 1);
		doc.put("group", group);
		doc.put("upstreamBaseline", baselineHeader());
		return doc;
	}

	public static void writeUtf8Lf(Path path, String content) throws IOException {
		String normalized = content.replace("\r\n", "\n").replace("\r", "\n");
		if (!normalized.endsWith("\n")) {
			normalized = normalized + "\n";
		}
		Files.createDirectories(path.getParent());
		Files.write(path, normalized.getBytes(StandardCharsets.UTF_8));
	}

	public static String toPrettyJson(Object value) {
		StringBuilder sb = new StringBuilder(16384);
		writeValue(sb, value, 0);
		sb.append('\n');
		return sb.toString();
	}

	@SuppressWarnings("unchecked")
	private static void writeValue(StringBuilder sb, Object value, int indent) {
		if (value == null) {
			sb.append("null");
		} else if (value instanceof Boolean b) {
			sb.append(b ? "true" : "false");
		} else if (value instanceof Integer || value instanceof Short || value instanceof Byte) {
			sb.append(value.toString());
		} else if (value instanceof Long) {
			throw new IllegalArgumentException("Do not serialize raw 64-bit Long as JSON number; use longValue() string/hex encoding.");
		} else if (value instanceof Float || value instanceof Double) {
			throw new IllegalArgumentException("Do not serialize raw Float/Double as JSON number; use floatValue() hex bit encoding.");
		} else if (value instanceof String s) {
			writeString(sb, s);
		} else if (value instanceof Map<?, ?> map) {
			writeObject(sb, (Map<String, Object>) map, indent);
		} else if (value instanceof List<?> list) {
			writeArray(sb, list, indent);
		} else {
			throw new IllegalArgumentException("Unsupported JSON value type: " + value.getClass().getName());
		}
	}

	private static void writeObject(StringBuilder sb, Map<String, Object> map, int indent) {
		if (map.isEmpty()) {
			sb.append("{}");
			return;
		}
		sb.append("{\n");
		int index = 0;
		int size = map.size();
		for (Map.Entry<String, Object> entry : map.entrySet()) {
			appendIndent(sb, indent + 2);
			writeString(sb, entry.getKey());
			sb.append(": ");
			writeValue(sb, entry.getValue(), indent + 2);
			if (++index < size) {
				sb.append(',');
			}
			sb.append('\n');
		}
		appendIndent(sb, indent);
		sb.append('}');
	}

	private static void writeArray(StringBuilder sb, List<?> list, int indent) {
		if (list.isEmpty()) {
			sb.append("[]");
			return;
		}
		if (isCompactPrimitiveArray(list)) {
			sb.append('[');
			for (int i = 0; i < list.size(); i++) {
				if (i > 0) {
					sb.append(", ");
				}
				writeValue(sb, list.get(i), indent);
			}
			sb.append(']');
			return;
		}
		sb.append("[\n");
		for (int i = 0; i < list.size(); i++) {
			appendIndent(sb, indent + 2);
			writeValue(sb, list.get(i), indent + 2);
			if (i + 1 < list.size()) {
				sb.append(',');
			}
			sb.append('\n');
		}
		appendIndent(sb, indent);
		sb.append(']');
	}

	private static boolean isCompactPrimitiveArray(List<?> list) {
		if (list.size() > 64) {
			return false;
		}
		for (Object item : list) {
			if (item instanceof Map<?, ?> || item instanceof List<?>) {
				return false;
			}
			if (item instanceof String s && s.length() > 36) {
				return false;
			}
		}
		// Keep grid row arrays multi-line for readability.
		if (list.get(0) instanceof String s && list.size() >= 3 && (s.indexOf('#') >= 0 || s.matches("[01]{5,}"))) {
			return false;
		}
		return true;
	}

	private static void writeString(StringBuilder sb, String s) {
		sb.append('"');
		for (int i = 0; i < s.length(); i++) {
			char c = s.charAt(i);
			switch (c) {
				case '"' -> sb.append("\\\"");
				case '\\' -> sb.append("\\\\");
				case '\b' -> sb.append("\\b");
				case '\f' -> sb.append("\\f");
				case '\n' -> sb.append("\\n");
				case '\r' -> sb.append("\\r");
				case '\t' -> sb.append("\\t");
				default -> {
					if (c < 0x20) {
						sb.append(String.format(Locale.ROOT, "\\u%04X", (int) c));
					} else {
						sb.append(c);
					}
				}
			}
		}
		sb.append('"');
	}

	private static void appendIndent(StringBuilder sb, int count) {
		for (int i = 0; i < count; i++) {
			sb.append(' ');
		}
	}
}
