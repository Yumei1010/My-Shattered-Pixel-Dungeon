package com.myshatteredpixeldungeon.reference;

import com.watabou.noosa.Game;

import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.Locale;

/**
 * Minimal JVM reference runner for R-001.
 * Executes verbatim upstream Shattered Pixel Dungeon 4.0.3 sources and emits
 * deterministic UTF-8 LF fixture JSON and raw execution logs per group.
 */
public final class UpstreamReferenceRunner {

	public static void main(String[] args) throws Exception {
		String group = "all";
		Path outputDir = null;

		for (int i = 0; i < args.length; i++) {
			switch (args[i]) {
				case "--group" -> {
					if (i + 1 >= args.length) {
						throw new IllegalArgumentException("Missing value for --group");
					}
					group = args[++i].toLowerCase(Locale.ROOT);
				}
				case "--output-dir" -> {
					if (i + 1 >= args.length) {
						throw new IllegalArgumentException("Missing value for --output-dir");
					}
					outputDir = Paths.get(args[++i]);
				}
				default -> throw new IllegalArgumentException("Unknown argument: " + args[i]);
			}
		}

		if (outputDir == null) {
			throw new IllegalArgumentException("Required argument --output-dir was not provided.");
		}

		Game.clearReportedExceptions();

			switch (group) {
				case "rng" -> RngReferenceSuite.generate(outputDir.resolve("rng"));
				case "path" -> PathReferenceSuite.generate(outputDir.resolve("path"));
				case "fov" -> FovReferenceSuite.generate(outputDir.resolve("fov"));
				case "all" -> {
					RngReferenceSuite.generate(outputDir.resolve("rng"));
					PathReferenceSuite.generate(outputDir.resolve("path"));
					FovReferenceSuite.generate(outputDir.resolve("fov"));
				}
				default -> throw new IllegalArgumentException("Unsupported --group value: " + group + " (expected rng, path, fov, or all)");
			}

		if (!Game.drainReportedExceptions().isEmpty()) {
			throw new IllegalStateException("Unexpected undrained diagnostic exception remained after suite completion.");
		}
	}
}
