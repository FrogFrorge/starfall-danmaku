// Replays. The simulation is deterministic: one stream of dice from a known seed, stepped at a fixed
// 60 Hz, reading nothing from the outside but the player's input. So a whole run fits in a seed plus
// one byte per step, and playing it back is only a matter of feeding those bytes in again instead of
// the keyboard.
//
// Two things make that true, and both are set up here: every run reseeds the dice (see StartGame), and
// the input is recorded per simulation step, not per drawn frame — a slow frame runs Step twice, and a
// per-frame recording would drift away from the run it came from.
//
// Files live in user://replays/, named after the moment they were saved. Every run that ends writes
// one, and the oldest go once there are more than KeepFiles.
using System.Collections.Generic;
using Godot;

namespace DanmakuSTG;

/** What a replay knows about itself: enough to set the run up again, and enough to list it. */
public sealed class FReplayInfo
{
	public string Path = "";
	public int Seed;
	public int Character, Difficulty;
	public int Mode;              // 0 main, 1 Extra, 2 Extra-IF, 3 stage practice, 4 seal drill
	public int Stage, Spell, Dir;
	public long Score;
	public int Year, Month, Day, Hour, Minute;
	public int Frames;
	public bool bCleared;
	public string Version = "";
}

public partial class DanmakuWorld
{
	const string ReplayDir = "user://replays";
	const uint ReplayMagic = 0x52505353u;
	const int ReplayFormat = 1;
	const int KeepFiles = 24;
	const int CheckEvery = 600;   // a score sample every ten seconds, so a replay that goes wrong says so

	public bool bRecording = false;
	public bool bPlayingReplay = false;
	public bool bReplayDesync = false;
	public bool bReplayOver = false;     // the stream ran out but the run is still on screen
	public int ReplayFrame = 0;
	public int ReplayLength = 0;
	public int ReplayCursor = 0;
	public List<FReplayInfo> ReplayFiles = new();
	public FReplayInfo PlayInfo = null;

	readonly List<byte> RecInput = new();
	readonly List<long> RecCheck = new();
	byte[] PlayInput = System.Array.Empty<byte>();
	long[] PlayCheck = System.Array.Empty<long>();
	int RecSeed;
	public int DesyncSlot = -1;
	public long DesyncWant, DesyncGot;
	bool bReplayActive;   // this step belongs to a run, so it is recorded or driven

	/** The run about to start will be written down. Bot and demo runs only when one is asked for. */
	public void BeginRecording(int Seed)
	{
		bRecording = !bPlayingReplay && (!bDemo || bWantReplay);
		bReplayOver = false;
		ReplayFrame = 0;
		RecSeed = Seed;
		RecInput.Clear();
		RecCheck.Clear();
	}

	/** One byte holds everything the simulation reads from the player in a step. */
	static byte PackInput(int X, int Y, bool bFocus, bool bShoot, bool bBomb, bool bStart)
	{
		int B = (X + 1) | ((Y + 1) << 2);
		if (bFocus) B |= 1 << 4;
		if (bShoot) B |= 1 << 5;
		if (bBomb)  B |= 1 << 6;
		if (bStart) B |= 1 << 7;
		return (byte)B;
	}

	/** Does this state belong to a run in progress? */
	static bool IsRunState(EDanmakuState S) =>
		S == EDanmakuState.Playing || S == EDanmakuState.StageClear || S == EDanmakuState.GameOver
		|| S == EDanmakuState.Clear || S == EDanmakuState.EndingScene;

	/** The top of a step: hands the recorded input to the simulation in place of the keyboard. */
	public void ReplayApply()
	{
		// Every state a run passes through, not only Playing: the results screens and the ending pages
		// take steps too, and the frame counter they advance is read by the simulation (Haru's bomb
		// halves enemy speed on odd frames). Count them and playback stays in step; skip them and a
		// results screen the watcher sits on a second longer pulls the whole run out of line.
		bReplayActive = !bPaused && IsRunState(State);
		if (!bReplayActive || !bPlayingReplay) return;
		if (ReplayFrame >= PlayInput.Length)
		{
			// Past the end of what was recorded: hands off the stick, but the watcher keeps the
			// buttons, so they can leave the end screen.
			CurInput.Move = FVector2f.Zero;
			CurInput.bShoot = false;
			CurInput.bFocus = false;
			bReplayOver = true;
			return;
		}
		byte B = PlayInput[ReplayFrame];
		var Move = new FVector2f((B & 3) - 1, ((B >> 2) & 3) - 1);
		if (!Move.IsNearlyZero()) Move = Move.GetSafeNormal();
		CurInput.Move = Move;
		CurInput.bFocus = (B & (1 << 4)) != 0;
		CurInput.bShoot = (B & (1 << 5)) != 0;
		bEdgeBomb = (B & (1 << 6)) != 0;
		bEdgeStart = (B & (1 << 7)) != 0;
		bEdgeLeft = bEdgeRight = bEdgeUp = bEdgeDown = bEdgeRestart = false;
		++ReplayFrame;
	}

	/** The end of a step, before the edges are wiped: writes down the input the step actually used. */
	public void ReplayRecord()
	{
		if (!bReplayActive) return;
		if (bPlayingReplay)
		{
			// a replay of the same run reaches the same score; if it does not, say so rather than
			// pretend this is what happened
			int Done = ReplayFrame - 1;
			if (Done >= 0 && Done % CheckEvery == 0)
			{
				int Slot = Done / CheckEvery;
				if (Slot < PlayCheck.Length && PlayCheck[Slot] != Score)
				{
					bReplayDesync = true;
					if (DesyncSlot < 0) { DesyncSlot = Slot; DesyncWant = PlayCheck[Slot]; DesyncGot = Score; }
				}
			}
			return;
		}
		if (!bRecording) return;
		int RX = CurInput.Move.X < -0.3f ? -1 : CurInput.Move.X > 0.3f ? 1 : 0;
		int RY = CurInput.Move.Y < -0.3f ? -1 : CurInput.Move.Y > 0.3f ? 1 : 0;
		if (ReplayFrame % CheckEvery == 0) RecCheck.Add(Score);
		RecInput.Add(PackInput(RX, RY, CurInput.bFocus, CurInput.bShoot, bEdgeBomb, bEdgeStart));
		++ReplayFrame;
	}

	/** The run ended. Keep it, unless there was nothing worth keeping. */
	public void SaveReplay(bool bClearedRun)
	{
		if (!bRecording) return;
		bRecording = false;
		if (RecInput.Count < 120) return;   // two seconds: that was a misclick, not a run
		DirAccess.MakeDirRecursiveAbsolute(ReplayDir);
		System.DateTime Now = System.DateTime.Now;
		string Name = System.FormattableString.Invariant(
			$"{Now.Year:0000}{Now.Month:00}{Now.Day:00}-{Now.Hour:00}{Now.Minute:00}{Now.Second:00}");
		using FileAccess F = FileAccess.Open($"{ReplayDir}/{Name}.rpy", FileAccess.ModeFlags.Write);
		if (F == null) return;
		F.Store32(ReplayMagic);
		F.Store32((uint)ReplayFormat);
		F.StorePascalString(Version);
		F.Store32((uint)RecSeed);
		F.Store8((byte)(int)Player.Character);
		F.Store8((byte)FMath.Clamp(Difficulty, 0, NumDifficulties));
		F.Store8((byte)ReplayMode());
		F.Store8((byte)FMath.Clamp(PracticeStage, 0, 31));
		F.Store16((ushort)FMath.Clamp(SpellCursor, 0, 0xFFFF));
		F.Store8((byte)FMath.Clamp(SurviveDir, 0, 3));
		F.Store8((byte)(bClearedRun ? 1 : 0));
		F.Store64((ulong)Score);
		F.Store16((ushort)Now.Year);
		F.Store8((byte)Now.Month);
		F.Store8((byte)Now.Day);
		F.Store8((byte)Now.Hour);
		F.Store8((byte)Now.Minute);
		F.Store32((uint)RecInput.Count);
		F.StoreBuffer(RecInput.ToArray());
		F.Store32((uint)RecCheck.Count);
		foreach (long C in RecCheck) F.Store64((ulong)C);
		F.Close();
		TrimReplays();
	}

	int ReplayMode()
	{
		if (bSpellPractice) return 4;
		if (bPractice) return 3;
		if (bIf) return 2;
		if (bExtra) return 1;
		return 0;
	}

	public static string ReplayModeLabel(FReplayInfo I) => I.Mode switch
	{
		1 => "Extra",
		2 => "Extra-IF",
		3 => "關卡練習",
		4 => "演武之印",
		_ => "主線",
	};

	/** Keeps the newest KeepFiles and drops the rest. */
	static void TrimReplays()
	{
		List<string> Files = ListReplayFiles();
		for (int i = KeepFiles; i < Files.Count; ++i) DirAccess.RemoveAbsolute(Files[i]);
	}

	/** Every replay on this machine, newest first (the names are timestamps). */
	public static List<string> ListReplayFiles()
	{
		var Out = new List<string>();
		using DirAccess D = DirAccess.Open(ReplayDir);
		if (D == null) return Out;
		foreach (string Name in D.GetFiles()) if (Name.EndsWith(".rpy")) Out.Add($"{ReplayDir}/{Name}");
		Out.Sort((A, B) => string.CompareOrdinal(B, A));
		return Out;
	}

	/** Reads a replay's header. Null if the file is not one of ours, or is of a format we dropped. */
	public static FReplayInfo ReadReplayInfo(string Path)
	{
		using FileAccess F = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
		if (F == null) return null;
		if (F.Get32() != ReplayMagic || F.Get32() != (uint)ReplayFormat) return null;
		var I = new FReplayInfo { Path = Path };
		I.Version = F.GetPascalString();
		I.Seed = (int)F.Get32();
		I.Character = F.Get8();
		I.Difficulty = F.Get8();
		I.Mode = F.Get8();
		I.Stage = F.Get8();
		I.Spell = F.Get16();
		I.Dir = F.Get8();
		I.bCleared = F.Get8() != 0;
		I.Score = (long)F.Get64();
		I.Year = F.Get16();
		I.Month = F.Get8();
		I.Day = F.Get8();
		I.Hour = F.Get8();
		I.Minute = F.Get8();
		I.Frames = (int)F.Get32();
		return I;
	}

	/** The list the replay screen shows. */
	public void RefreshReplayList()
	{
		ReplayFiles.Clear();
		foreach (string P in ListReplayFiles())
		{
			FReplayInfo I = ReadReplayInfo(P);
			if (I != null) ReplayFiles.Add(I);
		}
		ReplayCursor = FMath.Clamp(ReplayCursor, 0, FMath.Max(0, ReplayFiles.Count - 1));
	}

	/** Sets the run up exactly as it was, then lets the recorded input play it. */
	public void StartReplay(FReplayInfo Info)
	{
		if (Info == null) return;
		using (FileAccess F = FileAccess.Open(Info.Path, FileAccess.ModeFlags.Read))
		{
			if (F == null) return;
			F.Get32(); F.Get32(); F.GetPascalString();
			F.Get32(); F.Get8(); F.Get8(); F.Get8(); F.Get8(); F.Get16(); F.Get8(); F.Get8();
			F.Get64();
			F.Get16(); F.Get8(); F.Get8(); F.Get8(); F.Get8();
			int N = (int)F.Get32();
			PlayInput = F.GetBuffer(N);
			int C = (int)F.Get32();
			PlayCheck = new long[C];
			for (int i = 0; i < C; ++i) PlayCheck[i] = (long)F.Get64();
		}
		if (PlayInput.Length == 0) return;

		PlayInfo = Info;
		ReplayLength = PlayInput.Length;
		bPlayingReplay = true;
		bRecording = false;
		bReplayDesync = false;
		bReplayOver = false;
		ReplayFrame = 0;

		// the same mode, the same character, the same dice
		bSpellPractice = Info.Mode == 4;
		bPractice = Info.Mode == 3 || Info.Mode == 4;
		bExtra = Info.Mode == 1 || Info.Mode == 2;
		bIf = Info.Mode == 2;
		Difficulty = FMath.Clamp(Info.Difficulty, 0, NumDifficulties);
		PracticeStage = Info.Stage;
		if (bSpellPractice && IsValidSpellIndex(Info.Spell))
		{
			FSpellEntry E = SpellEntries()[Info.Spell];
			SpellCursor = Info.Spell;
			PracticeDef = E.Def;
			PracticePhase = E.Phase;
			PracticeStage = E.Stage;
		}
		ReplaySeed = Info.Seed;
		bDemoHits = true;   // a replay has to be able to die, even in a test run that would not
		StartGame((ECharacter)FMath.Clamp(Info.Character, 0, NumCharacters - 1));
		SurviveDir = FMath.Clamp(Info.Dir, 0, 3);   // StartGame reads it off the character; the file wins
	}

	public void StopReplay()
	{
		bPlayingReplay = false;
		bReplayDesync = false;
		bReplayOver = false;
		PlayInfo = null;
		PlayInput = System.Array.Empty<byte>();
		PlayCheck = System.Array.Empty<long>();
	}
}
