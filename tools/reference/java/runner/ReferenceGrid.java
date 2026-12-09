package com.myshatteredpixeldungeon.reference;

import java.util.ArrayList;
import java.util.List;

/**
 * Row-major ASCII test map ('#' = wall, '.' = open) shared by the path and FOV suites.
 *
 * The grid only encodes cell contents; it does not implement any upstream rule.
 * Row-major indexing matches the upstream `cell = x + y * width` convention.
 */
final class ReferenceGrid {

	final int width;
	final int height;
	private final List<String> rows;
	private final char[] cells;

	private ReferenceGrid(List<String> rows) {
		if (rows.isEmpty()) {
			throw new IllegalArgumentException("Grid needs at least one row");
		}
		this.height = rows.size();
		this.width = rows.get(0).length();
		this.rows = List.copyOf(rows);
		this.cells = new char[width * height];
		for (int y = 0; y < height; y++) {
			String row = rows.get(y);
			if (row.length() != width) {
				throw new IllegalArgumentException("Ragged grid row " + y + ": " + row.length() + " != " + width);
			}
			for (int x = 0; x < width; x++) {
				char c = row.charAt(x);
				if (c != '#' && c != '.') {
					throw new IllegalArgumentException("Unsupported grid glyph '" + c + "' at " + x + "," + y);
				}
				cells[x + y * width] = c;
			}
		}
	}

	static ReferenceGrid of(String... rows) {
		List<String> list = new ArrayList<>(rows.length);
		for (String row : rows) {
			list.add(row);
		}
		return new ReferenceGrid(list);
	}

	List<String> rows() {
		return rows;
	}

	char at(int cell) {
		return cells[cell];
	}

	boolean isWall(int cell) {
		return cells[cell] == '#';
	}

	int cell(int x, int y) {
		return x + y * width;
	}

	int x(int cell) {
		return cell % width;
	}

	int y(int cell) {
		return cell / width;
	}

	boolean[] passable() {
		boolean[] out = new boolean[cells.length];
		for (int i = 0; i < cells.length; i++) {
			out[i] = cells[i] != '#';
		}
		return out;
	}

	boolean[] blocking() {
		boolean[] out = new boolean[cells.length];
		for (int i = 0; i < cells.length; i++) {
			out[i] = cells[i] == '#';
		}
		return out;
	}

	/** Renders a boolean field over this grid as '#' (true) / '.' (false) rows. */
	List<Object> render(boolean[] field) {
		return render(field, '#', '.');
	}

	List<Object> render(boolean[] field, char on, char off) {
		if (field.length != cells.length) {
			throw new IllegalArgumentException("Field length " + field.length + " != grid size " + cells.length);
		}
		List<Object> out = new ArrayList<>(height);
		for (int y = 0; y < height; y++) {
			StringBuilder sb = new StringBuilder(width);
			for (int x = 0; x < width; x++) {
				sb.append(field[x + y * width] ? on : off);
			}
			out.add(sb.toString());
		}
		return out;
	}

	/** Description of one cell for fixture readability. */
	java.util.Map<String, Object> describe(int cell) {
		java.util.Map<String, Object> m = ReferenceJsonWriter.obj();
		m.put("cell", cell);
		m.put("x", x(cell));
		m.put("y", y(cell));
		return m;
	}
}
