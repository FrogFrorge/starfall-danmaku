// Extra-IF's survival card. Which one you get depends on the quarter of the sky you walked into
// at the character select: 東 混沌, 南 饕餮, 西 窮奇, 北 檮杌. Each beast survives you its own way.
using static DanmakuSTG.StageIfLocals;

namespace DanmakuSTG;

public partial class DanmakuWorld
{
	// SurviveVars, cleared when the card begins:
	//   混沌 0..3 the line he is flying along, 4 the cycle he started
	//   饕餮 0 the mouth's radius
	//   窮奇 0 frames until the next pass, 1 the gap between passes, 2 which way he is going, 3 the pass's row
	public void IF_QuadSurvive(int T)
	{
		switch (SurviveDir)
		{
		case 1:  IF_SurviveTaotie(T); break;
		case 2:  IF_SurviveQiongqi(T); break;
		case 3:  IF_SurviveTaowu(T); break;
		default: IF_SurviveHundun(T); break;
		}
	}

	// =====================================================================================
	// 東方・混沌 — a tidy grid of colour that chaos knocks out of true
	// =====================================================================================

	const int ChaosCross = 60, ChaosGone = 30;            // a second to cross, half a second away
	const int ChaosCycle = ChaosCross + ChaosGone;

	public void IF_SurviveHundun(int T)
	{
		Boss.MoveTime = Boss.MoveDur;
		if (T <= 1) ChaosGrid();

		bool bStill = T >= 1800;        // the last ten seconds: he stops, and only the rings push
		if (bStill)
		{
			Boss.bHidden = false;
			Boss.Pos = FMath.Lerp(Boss.Pos, new FVector2f(FieldW * 0.5f, FieldH * 0.42f), 0.08f);
			if (T == 1800) ChaosRing(true);   // one ring, and it never leaves: it reflects until the card runs out
		}
		else
		{
			int Ph = T % ChaosCycle;
			if (Ph == ChaosCross) ChaosLine();      // the moment he leaves, the next line is marked out
			if (Ph == 0) Sfx(ESfx.Bamboo);
			Boss.bHidden = Ph >= ChaosCross;
			if (!Boss.bHidden)
			{
				float A = (float)Ph / ChaosCross;
				FVector2f From = new FVector2f(SurviveVars[0], SurviveVars[1]);
				FVector2f To = new FVector2f(SurviveVars[2], SurviveVars[3]);
				Boss.Pos = FMath.Lerp(From, To, A);
				ChaosShove(Boss.Pos, (To - From).GetSafeNormal(), 30f, 1.9f);
				// after ten seconds he howls on the way past: once, then twice
				if (T >= 1200) { if (Ph == 20 || Ph == 40) ChaosRing(); }
				else if (T >= 600 && Ph == 30) ChaosRing();
			}
		}

		// only the last ring pushes the grid about — it is doing his job for him now; the ones he throws
		// while crossing pass straight through the still danmaku (they can still hit you)
		foreach (FBullet B in Bullets)
		{
			if (!B.bDead && B.Behavior == BehChaosRing && B.Param == 1) ChaosShove(B.Pos, Dir(B.Angle), 12f, 1.6f);
		}
	}

	/** The 10 x 10 of still, coloured danmaku that the whole card is played against. */
	void ChaosGrid()
	{
		const int N = 10;
		for (int y = 0; y < N; ++y)
		{
			for (int x = 0; x < N; ++x)
			{
				var At = new FVector2f(42f + x * (FieldW - 84f) / (N - 1), 64f + y * (FieldH - 140f) / (N - 1));
				FBullet B = Fire(At, 0f, 0f, EBulletShape.Medium, Rainbow((x + y * N) * 7.3f));
				B.Motion = 2;
				B.Vel = FVector2f.Zero;
				B.Behavior = BehChaosBlock;
				B.bBombProof = true;
			}
		}
	}

	/** Where he comes in and where he goes out: a straight line clean across the field, through a point
	 *  picked at random, at an angle picked at random — and the line is marked before he runs it. */
	void ChaosLine()
	{
		float A = Rng.FRandRange(0f, 360f);
		FVector2f Through = new FVector2f(Rng.FRandRange(30f, FieldW - 30f), Rng.FRandRange(30f, FieldH - 30f));
		FVector2f D = Dir(A);
		// where that line enters and leaves the window: he takes his second to cross what you can see,
		// however long or short the chord happens to be
		float TIn = -99999f, TOut = 99999f;
		if (FMath.Abs(D.X) > 0.0001f)
		{
			float T0 = -Through.X / D.X, T1 = (FieldW - Through.X) / D.X;
			TIn = FMath.Max(TIn, FMath.Min(T0, T1));
			TOut = FMath.Min(TOut, FMath.Max(T0, T1));
		}
		if (FMath.Abs(D.Y) > 0.0001f)
		{
			float T0 = -Through.Y / D.Y, T1 = (FieldH - Through.Y) / D.Y;
			TIn = FMath.Max(TIn, FMath.Min(T0, T1));
			TOut = FMath.Min(TOut, FMath.Max(T0, T1));
		}
		const float Over = 46f;   // he comes from off-screen and carries on off the other side
		SurviveVars[0] = Through.X + D.X * (TIn - Over);
		SurviveVars[1] = Through.Y + D.Y * (TIn - Over);
		SurviveVars[2] = Through.X + D.X * (TOut + Over);
		SurviveVars[3] = Through.Y + D.Y * (TOut + Over);
		// the path he will take, shown for the half second he is away; it can't hurt you by itself
		FBeamHazard Mark = AddBeam(new FVector2f(SurviveVars[0], SurviveVars[1]), A, 26f, ChaosGone, 1, 1,
			new FLinearColor(0.8f, 0.85f, 1f));
		Mark.bHarmless = true;
		Mark.bQuiet = true;
	}

	void ChaosRing(bool bKeep = false)
	{
		int N = Cnt(20);
		float Base = Rng.FRandRange(0f, 360f);
		for (int i = 0; i < N; ++i)
		{
			FBullet B = Fire(Boss.Pos, 2.3f, Base + 360f * i / N, EBulletShape.Small, Pearl);
			B.Behavior = BehChaosRing;
			B.bBombProof = true;

			if (bKeep)
			{
				// the last one he throws: it bounces around the room instead of stopping at the wall
				B.Param = 1;
				B.Bounces = 999999;
				B.WallMask = 1 | 2 | 4;
			}
		}
	}

	/** Anything of the grid this touches is knocked away, mostly the way the thing that hit it was going,
	 *  and never into the wall it is already lying against. */
	void ChaosShove(FVector2f At, FVector2f Way, float Reach, float Force)
	{
		foreach (FBullet B in Bullets)
		{
			if (B.bDead || B.Behavior != BehChaosBlock) continue;
			FVector2f D = B.Pos - At;
			float L2 = D.X * D.X + D.Y * D.Y;
			if (L2 > Reach * Reach || L2 < 0.0001f) continue;
			float L = FMath.Sqrt(L2);
			// struck by something moving: it goes the way that thing was going, nudged off to the side
			FVector2f Push = Way * (Force * 0.85f) + D * (Force * 0.45f / L);
			// against a wall already? then it can only come back into the room
			if (B.Pos.X < 14f && Push.X < 0f) Push.X = -Push.X;
			if (B.Pos.X > FieldW - 14f && Push.X > 0f) Push.X = -Push.X;
			if (B.Pos.Y < 14f && Push.Y < 0f) Push.Y = -Push.Y;
			if (B.Pos.Y > FieldH - 14f && Push.Y > 0f) Push.Y = -Push.Y;
			B.Vel = B.Vel * 0.5f + Push;
			Sfx(ESfx.Knock);   // half as loud and half as often as the usual break
		}
	}

	// =====================================================================================
	// 南方・饕餮 — the maw rides on you, and eats the ring you are hiding in
	// =====================================================================================

	public void IF_SurviveTaotie(int T)
	{
		PlaceBoss(new FVector2f(FieldW * 0.5f, 90f));
		// the mouth sits on the player and opens wider and wider: eight times its first size by 35 s
		float K = 1f + 7f * FMath.Clamp(T / 2100f, 0f, 1f);
		SurviveVars[0] = GrazeRadius * K;
		MawRadius = SurviveVars[0];
		if (T == 1 || T % 180 == 0) TaotieRing();   // one at once, then one every three seconds

		// everything the mouth touches is swallowed, so the ring never reaches you: that is what keeps
		// you alive. What it spits back is the problem — each piece comes back at you, and they pile up.
		float R = SurviveVars[0];
		foreach (FBullet B in Bullets)
		{
			if (B.bDead || B.Behavior != BehTaotieYellow) continue;
			FVector2f D = B.Pos - Player.Pos;
			float L2 = D.X * D.X + D.Y * D.Y;
			if (L2 > R * R) continue;
			// everything the mouth touches is swallowed and spat straight back at you
			// spat back from the edge of the mouth, never from on top of you
			float L = FMath.Sqrt(FMath.Max(1f, L2));
			if (L < R - 2f) B.Pos = Player.Pos + D * ((R - 2f) / L);
			B.Behavior = 0;
			B.Motion = 0;
			B.Angle = AimAngle(B.Pos);
			B.Speed = 0f;
			B.Accel = TaotieYellowSpeed * 2f / 120f;
			B.MaxSpeed = TaotieYellowSpeed * 2f;
			B.Color = Jade;
			B.Shape = EBulletShape.Rice;
			B.Scale = 1f;   // and it is never taken back: what he spits out stays out
			AddParticle(B.Pos, V2.ZeroVector, 40f, Jade, 8, true);
		}
	}

	const float TaotieYellowSpeed = 0.9f;

	/** A ring closing on the middle of the field with one gap in it, barely wide enough to matter.
	 *  One every three seconds, so there is room to read them. */
	void TaotieRing()
	{
		const float R = 280f;
		FVector2f C = new FVector2f(FieldW * 0.5f, FieldH * 0.5f);
		int N = Cnt(44);
		int Gap = Rng.RandRange(0, N - 1);
		float Base = Rng.FRandRange(0f, 360f);
		for (int i = 0; i < N; ++i)
		{
			if (i == Gap) continue;
			float A = Base + 360f * i / N;
			FBullet B = Fire(C + Dir(A) * R, TaotieYellowSpeed, A + 180f, EBulletShape.Medium, Bronze);
			B.Behavior = BehTaotieYellow;
		}
	}

	// =====================================================================================
	// 西方・窮奇 — he crosses the field again and again, faster each time, until only the light is left
	// =====================================================================================

	const int QiongqiDash = 18;     // 0.3 s across
	// the same two feathers his own card 窮奇之翼 sheds, purple and white, with one tone between them
	static readonly FLinearColor[] WingFeather = { Indigo, Silver, Indigo, new FLinearColor(0.62f, 0.68f, 0.95f) };

	public void IF_SurviveQiongqi(int T)
	{
		Boss.MoveTime = Boss.MoveDur;
		if (T <= 1)
		{
			SurviveVars[0] = 1f;       // frames until the next pass
			SurviveVars[1] = 120f;     // the gap between passes, shortening every time
			SurviveVars[2] = 1f;       // +1 rightwards, -1 leftwards
			SurviveVars[3] = FieldH * 0.3f;
			Boss.bHidden = true;
		}

		SurviveVars[0] -= 1f;
		if (SurviveVars[0] <= 0f)
		{
			SurviveVars[0] = SurviveVars[1];
			SurviveVars[1] = FMath.Max(6f, SurviveVars[1] - 6f);   // 0.1 s quicker each pass, down to 0.1 s
			SurviveVars[2] = -SurviveVars[2];
			SurviveVars[3] = Rng.FRandRange(44f, FieldH * 0.5f);   // he keeps to the top half of the window
			SurviveVars[4] = QiongqiDash;                          // frames left in this pass
			if (SurviveVars[1] <= 30f)
			{
				// too quick to see him now: a black line across the sky stands in for him, with no warning
				// and no sound of its own — the rush of the pass is all you get
				FBeamHazard L = AddBeam(new FVector2f(SurviveVars[2] > 0f ? -8f : FieldW + 8f, SurviveVars[3]),
					SurviveVars[2] > 0f ? 0f : 180f, 13f, 0, 5, 10, new FLinearColor(0.12f, 0.05f, 0.2f));
				L.bQuiet = true;
				// the laser is there all at once, so its feathers are too
				for (int i = 0; i < 5; ++i) QiongqiFeather(Rng.FRandRange(20f, FieldW - 20f), SurviveVars[3]);
			}
			Sfx(ESfx.Bamboo);     // the same rushing growl the bamboo makes when it shoots up
		}

		// the dash itself: right across the field and out the other side, shedding a feather each time he
		// passes one of the five places it was decided they would fall
		if (SurviveVars[4] > 0f)
		{
			int Was = (int)SurviveVars[4];
			SurviveVars[4] -= 1f;
			float A = 1f - SurviveVars[4] / QiongqiDash;
			float X = SurviveVars[2] > 0f ? -30f + A * (FieldW + 60f) : FieldW + 30f - A * (FieldW + 60f);
			Boss.Pos = new FVector2f(X, SurviveVars[3]);
			Boss.bHidden = SurviveVars[1] <= 30f;
			int Step = QiongqiDash / 5;
			if (!Boss.bHidden && Was % Step == 0 && X > 10f && X < FieldW - 10f) QiongqiFeather(X, Boss.Pos.Y);
		}
		else
		{
			Boss.bHidden = true;
		}
	}

	/** One feather shaken loose where he just was, falling the way 嵐's rain falls. */
	void QiongqiFeather(float X, float Y)
	{
		var At = new FVector2f(X, Y + Rng.FRandRange(-8f, 8f));
		FBullet F = FireVec(At, Dir(Rng.FRandRange(200f, 340f)) * Rng.FRandRange(1.6f, 2.6f),
			EBulletShape.Rice, WingFeather[Rng.RandRange(0, WingFeather.Length - 1)]);
		F.Gravity = new FVector2f(0f, Rng.FRandRange(0.045f, 0.07f));
		F.Spin = Rng.FRandRange(-4f, 4f);
	}

	// =====================================================================================
	// 北方・檮杌 — the stone that will not yield, rolling the walls and shaking bullets loose
	// =====================================================================================

	public void IF_SurviveTaowu(int T)
	{
		PlaceBoss(new FVector2f(FieldW * 0.5f, 80f));
		if (T == 1)
		{
			// one stone, and that is all: from here it only ever gets more by breaking in two
			FBullet S = Fire(Boss.Pos + new FVector2f(Rng.FRandRange(-40f, 40f), 10f), 0f, 90f, EBulletShape.Large, Iron);
			S.Motion = 2;
			S.Vel = new FVector2f(0f, 1.5f);      // the speed of the stone in 不退之陣
			S.Behavior = BehTaowuStone;
			S.Scale = 1.4f;
			S.Radius *= 1.4f;
			S.bBombProof = true;
		}
	}

	/** The row of small red bullets a stone shakes out of the wall it just struck: the wall is cut into
	 *  five equal lengths and one bullet comes out somewhere inside each of them. */
	public void TaowuShards(FVector2f At, int Side)
	{
		FVector2f In = Side == 0 ? new FVector2f(1f, 0f) : Side == 1 ? new FVector2f(-1f, 0f)
			: Side == 2 ? new FVector2f(0f, 1f) : new FVector2f(0f, -1f);
		bool bVertical = Side <= 1;              // a side wall: the row runs down it
		float Span = bVertical ? FieldH : FieldW;
		const int Parts = 5;
		for (int i = 0; i < Parts; ++i)
		{
			float U = (i + Rng.FRand()) * Span / Parts;
			FVector2f P = bVertical ? new FVector2f(At.X, U) : new FVector2f(U, At.Y);
			P.X = FMath.Clamp(P.X, 6f, FieldW - 6f);
			P.Y = FMath.Clamp(P.Y, 6f, FieldH - 6f);
			Fire(P, 1.25f, AngleOf(In), EBulletShape.Small, Crimson);
		}
		Burst(At, 6, Iron, 2f, 8f, 14);
		Sfx(ESfx.Break);
	}
}
