package com.shatteredpixel.shatteredpixeldungeon;

import com.watabou.noosa.Game;

/**
 * Minimal diagnostic-only stub for compiling verbatim upstream
 * com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster
 * without pulling in Android/Desktop/libGDX game dependencies.
 *
 * Scope & limitation:
 * - Only implements reportException(Throwable) as called by ShadowCaster.castShadow().
 * - Delegates directly to the diagnostic Game.reportException recorder.
 * - Contains zero FOV, RNG, pathfinding, or gameplay logic.
 */
public final class ShatteredPixelDungeon {

	private ShatteredPixelDungeon() {
	}

	public static void reportException(Throwable tr) {
		Game.reportException(tr);
	}
}
