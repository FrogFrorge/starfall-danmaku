// The game's story: every conversation (before and after each fight) and the ending scenes, in Chinese with English.
// Story.Apply() writes these into the boss tables from Bosses.cs (replacing the older lines there); the English goes
// into Tr()'s table. Speakers: 0 the player, 1 the boss, 2 饕餮, 3 檮杌, 4 混沌, 5 窮奇.
// Characters: 蓮 (Ren) the village shrine's young onmyoji; 蒼 (Sou) a hunter, few words; 晴 (Haru) a wandering
// yamabushi, always hungry; 雪 (Yuki) a quiet puppeteer whose dolls ("孩子們") sense what people can't.
using Godot;

namespace DanmakuSTG;

/** One line: who says it, the Chinese, the English, the face they pull (null = read it off the
 *  wording), and the cues — where the boss sweeps in, where his theme starts, and whether the other
 *  character has walked off by now. */
public readonly record struct L(int S, string Zh, string En, EExpression? E = null,
	bool bEnter = false, bool bMusic = false, bool bAlone = false);

public static partial class Story
{
	/** One conversation per player character, in ECharacter order (蓮, 蒼, 晴, 雪). An empty array keeps no lines. */
	public sealed record Talk(L[] Ren, L[] Sou, L[] Haru, L[] Yuki)
	{
		public L[] For(int C) => C switch { 0 => Ren, 1 => Sou, 2 => Haru, _ => Yuki };
	}

	static readonly L[] None = System.Array.Empty<L>();
	static bool bApplied;

	static void Fill(List<FDialogueLine>[] Target, Talk T)
	{
		if (T == null) return;
		for (int c = 0; c < 4; ++c)
		{
			Target[c].Clear();
			foreach (var Line in T.For(c))
			{
				EExpression Face = Line.E ?? (Line.S == 0 ? ExpressionFor(Line.Zh) : EExpression.Idle);
				Target[c].Add(new FDialogueLine(Line.S, Line.Zh, Face, Line.bEnter, Line.bMusic, Line.bAlone));
			}
		}
	}

	/** The face that fits a line, read off how it is written. Only the player characters have more than one
	 *  face, so this is only asked for their lines; anything unremarkable stays on the idle one. */
	public static EExpression ExpressionFor(string Zh)
	{
		if (string.IsNullOrEmpty(Zh)) return EExpression.Idle;
		bool Has(params string[] Words) { foreach (var W in Words) if (Zh.Contains(W)) return true; return false; }
		if (Has("休想", "可惡", "別想", "還回來", "不准", "放開", "住手", "才不")) return EExpression.Angry;
		if (Has("什麼？", "怎麼會", "哇", "咦", "欸", "！？", "真的假的")) return EExpression.Shock;
		if (Has("對不起", "抱歉", "……可是", "好可憐", "難過", "孤單", "寂寞", "對不住")) return EExpression.Worried;
		if (Has("好耶", "太好了", "謝謝", "哈哈", "好香", "好吃", "開心")) return EExpression.Happy;
		if (Zh.Contains("？")) return EExpression.Confused;
		if (Zh.Contains("！")) return EExpression.Shock;
		return EExpression.Idle;
	}

	/** Writes the story into the boss tables (called once from FindBossDef). */
	public static void Apply(Func<int, FBossDef> Find)
	{
		if (bApplied) return;
		bApplied = true;
		for (int s = 0; s <= DanmakuWorld.IfStage; ++s)
		{
			FBossDef D = Find(s);
			if (D == null) continue;
			Fill(D.Dialogue, Before[s]);
			Fill(D.Ending, After[s]);
		}
		FBossDef Ex = Find(DanmakuWorld.ExtraStage);
		if (Ex?.Midboss != null) Fill(Ex.Midboss.Dialogue, ExMid);
		FBossDef If = Find(DanmakuWorld.IfStage);
		if (If != null)
		{
			// the road beast each character meets: 蓮 窮奇, 蒼 檮杌, 晴 饕餮, 雪 混沌
			Talk[] Mids = { IfMidQiongqi, IfMidTaowu, IfMidTaotie, IfMidHundun };
			for (int c = 0; c < 4; ++c) if (If.CharMidboss[c] != null) Fill(If.CharMidboss[c].Dialogue, Mids[c]);
		}
	}

	/** Every Chinese line with its English (for Tr). */
	public static IEnumerable<(string Zh, string En)> AllPairs()
	{
		IEnumerable<Talk> Talks()
		{
			foreach (var T in Before) if (T != null) yield return T;
			foreach (var T in After) if (T != null) yield return T;
			yield return ExMid;
			yield return IfMidQiongqi; yield return IfMidTaowu; yield return IfMidTaotie; yield return IfMidHundun;
		}
		foreach (var T in Talks())
			for (int c = 0; c < 4; ++c)
				foreach (var Line in T.For(c)) yield return (Line.Zh, Line.En);
		foreach (var E in Endings)
		{
			yield return (E.Title, E.TitleEn);
			foreach (var P in E.Pages) foreach (var Line in P.Lines) yield return (Line.Zh, Line.En);
		}
		foreach (var P in EndingUi) yield return P;
	}

	// Before[s] / After[s]: the conversation before / after the fight of stage s (0..5 main, 6 Extra, 7 Extra-IF relay)
	static readonly Talk[] Before = { Stage1, Stage2, Stage3, Stage4, Stage5, Stage6, StageEx, StageIf };
	// 燁 says nothing after his fight any more: the screen whitens straight into the ending
	static readonly Talk[] After = { null, null, null, Stage4After, Stage5After, null, StageExAfter, StageIfAfter };
}
