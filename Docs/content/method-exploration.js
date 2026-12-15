(() => {
  "use strict";
  const add = window.BEPMethod;
  const menu = "BEPFTU.PageExplorationBattle.MenuActions";
  const passive = "BEPFTU.PageExplorationBattle.PassiveAbility_BEPFTUExplore";

  add("BEPFTU.PageExplorationBattle.GeneratedBook", "ToXml", [
    "生成済みのコアページから、外見・耐性・速度・光・パッシブを含む定義を作ります。探索用パッシブには探索のパッケージIDを付け、速度パッシブには本編のIDを使います。",
    "Builds a Key Page definition from the generated appearance, resistances, Speed, Light and passives. Exploration passives use the exploration package ID. The optional Speed passive uses its base-game ID."
  ], {}, [
    "生成時の体力と混乱抵抗値を保持した新しい `BookXmlInfo`。接待中のゲストにかかる倍率は含みません。",
    "A new `BookXmlInfo` with the original HP and Stagger Resist, before any reception-specific guest multipliers."
  ]);
  add("BEPFTU.PageExplorationBattle.GeneratedCard", "ToXml", [
    "生成済みのバトルページのコスト、射程、効果と各ダイスをゲーム用の定義に変換します。広域ページでは対象を `CardAffection.Team`、それ以外では `CardAffection.One` に設定します。",
    "Converts a generated Combat Page’s cost, range, effects and dice into a game definition. The target setting is `CardAffection.Team` for Mass Attacks and `CardAffection.One` for other pages."
  ], {}, [
    "新しい `DiceCardXmlInfo`。発動条件が `Trigger.Incinerate` の場合、効果説明を残し、使用時の `Script` は空にします。",
    "A new `DiceCardXmlInfo`. For `Trigger.Incinerate`, the effect description is preserved and the on-play `Script` is empty."
  ]);
  add(menu, "IsAvailable", [
    "拡張メニューで「ページ探索バトル」を選べるか確認します。探索中も本編へ戻るために使用できます。",
    "Checks whether Page Exploration Battle is available in the extra menu. During exploration the same command returns to the campaign."
  ], {}, [
    "機能の初期化が完了し、探索の接待中ではなく、図書館のメイン画面（`UIPhase.Sephirah`）を表示中なら `true`。",
    "`true` when initialization has completed, no exploration reception is active and the Library is on its main screen (`UIPhase.Sephirah`)."
  ]);
  add(menu, "Toggle", [
    "「ページ探索バトル」「追加ダイス」「追加キーワード」を有効にし、図書館で `IsAvailable()` を確認してから呼び出します。本編では探索用の所持品と司書を読み込み、探索中は進行状況を保存して本編に戻ります。利用できないときは何も変更しません。",
    "Enable Page Exploration Battle, Additional dice and Additional keywords. Check `IsAvailable()` in the Library before calling. From the campaign, this loads the exploration inventory and librarians. During exploration, it saves progress and returns to the campaign. If unavailable, it does nothing."
  ], {});

  add(passive, "GetSpeedDiceAdder", [
    "探索用パッシブのIDに応じて、速度ダイスの出目に加える値を返します。",
    "Computes the bonus to a Speed die’s roll from the exploration passive ID."
  ], {
    speedDiceResult: ["速度ダイスの出目。このパッシブでは出目にかかわらず補正は一定です。", "The rolled Speed value. This passive’s bonus is independent of the roll."]
  }, ["ID 1 なら `1`、それ以外は `0`。", "`1` for passive ID 1, otherwise `0`."]);
  add(passive, "GetBreakDamageReduction", [
    "攻撃で受ける混乱ダメージの軽減量を返します。",
    "Returns the reduction to incoming Stagger damage from attacks."
  ], {
    behavior: ["攻撃側のダイス。この軽減量はダイスの種類に依存しません。", "The attacking die. Its type does not affect this reduction."]
  }, ["ID 7 なら `1`、それ以外は `0`。", "`1` for passive ID 7, otherwise `0`."]);
  add(passive, "GetDamageReduction", [
    "攻撃で受ける体力ダメージの軽減量を返します。",
    "Returns the reduction to incoming HP damage from attacks."
  ], {
    behavior: ["攻撃側のダイス。この軽減量はダイスの種類に依存しません。", "The attacking die. Its type does not affect this reduction."]
  }, ["ID 29 なら `1`、それ以外は `0`。", "`1` for passive ID 29, otherwise `0`."]);
  add(passive, "MaxPlayPointAdder", [
    "装備者の光の最大値に加える量を返します。",
    "Returns the bonus to the wearer’s maximum Light."
  ], {}, ["ID 38 なら `1`、それ以外は `0`。", "`1` for passive ID 38, otherwise `0`."]);
  add(passive, "SpeedDiceNumAdder", [
    "現在の幕に追加する速度ダイスのスロット数を返します。",
    "Returns the number of extra Speed die slots for the current Scene."
  ], {}, [
    "ID 46 で第3幕、第6幕のように幕数が正の3の倍数なら `1`、それ以外は `0`。",
    "`1` for passive ID 46 on every third Scene, starting with Scene 3. Returns `0` otherwise."
  ]);
  add(passive, "OnRoundStart", [
    "幕ごとに攻撃的中・マッチ勝敗・被弾の回数をリセットします。第1幕はID 4 で保護2、5 でクイック3、6 で1枚ドロー。ID 33 は偶数幕に1枚引きます。体力が50%以下なら、ID 2 は体力を2回復し、45 は保護と混乱保護を2ずつ得ます。",
    "Resets this passive’s counters for hits, clash wins, clash losses and hits taken. On Scene 1, ID 4 grants 2 Protection, 5 grants 3 Haste and 6 draws a page. ID 33 draws a page on even Scenes. At 50% HP or less, ID 2 heals 2 HP and 45 grants 2 Protection and 2 Stagger Protection."
  ], {});
  add(passive, "OnRoundEnd", [
    "幕の終了時、ID 39 は手札が2枚以下なら1枚引きます。ID 41 は奇数幕の終了時に次の幕の瞬発を2得ます。",
    "At Scene end, ID 39 draws a page if at most two remain in hand. At the end of an odd Scene, ID 41 grants 2 Instant for the next Scene."
  ], {});
  add(passive, "BeforeRollDice", [
    "ロール前にダイスを補正します。ID 14 は元のコストが1以下なら最小値+1、37 は速度5以上なら最小値+2。威力+1の対象は、17 が毒状態の相手への攻撃、18 が回避、19 が防御、27 が反撃・拡張ダイス、30 が斬撃、31 が貫通、32 が打撃、43 が速度6以上の攻撃です。24 は体力25%以下、36 は体力最大、44 は元のコスト3以上、49 は感情レベル3以上のときにダイスの威力を1上げます。",
    "Before the roll, ID 14 raises the minimum by 1 at original cost 1 or less. ID 37 raises it by 2 at Speed 5 or higher. A +1 Power bonus applies to attacks against Poisoned targets (17), Evade (18), Block (19), Counter and other nonstandard dice (27), Slash (30), Pierce (31), Blunt (32) or attacks at Speed 6 or higher (43). Other IDs grant +1 Power at 25% HP or less (24), full HP (36), original cost 3 or higher (44) or Emotion Level 3 or higher (49)."
  ], {
    behavior: ["ロールするダイス。種類と、使用ページの元のコスト・速度・対象を確認し、このダイスに補正を加えます。", "The die about to roll. The passive checks its type and its page’s original cost, Speed and target, then modifies this die."]
  });
  add(passive, "BeforeGiveDamage", [
    "攻撃ダイスでダメージを与える直前に補正します。ID 15 は第1幕、20 は相手に出血があるときに体力ダメージ+2。ID 21 は相手に火傷があるときに混乱ダメージ+2。",
    "Modifies attack dice just before dealing damage. ID 15 adds 2 HP damage on Scene 1. ID 20 adds 2 HP damage against a target with Bleed. ID 21 adds 2 Stagger damage against a target with Burn."
  ], {
    behavior: ["ダメージを与えるダイス。攻撃ダイスの場合に使用ページの対象を調べます。", "The die dealing damage. For an attack die, its page supplies the target to check."]
  });
  add(passive, "OnSucceedAttack", [
    "その幕で最初の攻撃的中時、ID 3 は混乱抵抗値を2回復し、9 は相手に火傷1、23 は毒1を付与します。同じく初回の的中で、次の幕の相手にID 10 は出血2、16 は麻痺1、35 は虚弱1を付与します。ID 25 は2回目の的中時に光を1回復します。",
    "On the first hit of the Scene, ID 3 restores 2 Stagger Resist, 9 inflicts 1 Burn and 23 inflicts 1 Poison. That first hit inflicts 2 Bleed (10), 1 Paralysis (16) or 1 Feeble (35) for the next Scene. ID 25 restores 1 Light on the second hit."
  ], {
    behavior: ["的中した攻撃ダイス。状態異常の付与先は `behavior.card.target` です。", "The attack die that hit. Its `behavior.card.target` receives any inflicted status."]
  });
  add(passive, "OnWinParrying", [
    "ID 11 は防御ダイスでマッチに勝つたびに体力を2回復します。その幕の初勝利時、ID 12 は混乱抵抗値を3回復、28 は次の幕に瞬発1を獲得、50 は相手に次の幕に束縛と脆弱を2ずつ付与します。ID 40 は2勝目で1枚引きます。",
    "ID 11 heals 2 HP on each clash won with a Block die. On the first win of the Scene, ID 12 restores 3 Stagger Resist, 28 grants 1 Instant next Scene and 50 inflicts 2 Bind and 2 Fragile on the opponent next Scene. ID 40 draws a page on the second win."
  ], {
    behavior: ["マッチに勝利したダイス。防御ダイスかどうかと、効果を受ける相手の判定に使います。", "The die that won the clash. It identifies Block wins and the opponent affected by the passive."]
  });
  add(passive, "OnLoseParrying", [
    "その幕で最初にマッチに敗れたときだけ、次の幕の効果を予約します。ID 8 はクイック2、13 は忍耐1、34 はパワー1を得ます。ID 22 は相手に武装解除1を付与します。",
    "Only the first lost clash per Scene triggers these effects for the next Scene. ID 8 grants 2 Haste, 13 grants 1 Endurance, 34 grants 1 Strength and 22 inflicts 1 Disarm on the opponent."
  ], {
    behavior: ["マッチに敗れたダイス。ID 22 は使用ページの対象に武装解除を付与します。", "The die that lost the clash. ID 22 inflicts Disarm on its page’s target."]
  });
  add(passive, "OnTakeDamageByAttack", [
    "ID 42 は、その幕で初めて攻撃によるダメージを受けたときに攻撃者へ毒を2付与します。",
    "For ID 42, the first attack that deals positive damage to the wearer each Scene inflicts 2 Poison on the attacker."
  ], {
    atkDice: ["相手の攻撃ダイス。毒の付与先は `atkDice.card.owner` です。", "The incoming attack die. Its `atkDice.card.owner` receives the Poison."],
    dmg: ["受けたダメージ量。0以下のときはその幕の初回に数えません。", "Damage received. Zero or negative damage does not consume the first trigger of the Scene."]
  });
  add(passive, "OnKill", [
    "ID 26 は敵を倒すたびに装備者の体力を8回復します。",
    "For ID 26, each enemy kill restores 8 HP to the wearer."
  ], {
    target: ["倒したユニット。装備者と同じ陣営なら回復しません。", "Unit killed. A unit from the wearer’s faction does not trigger healing."]
  });
  add(passive, "OnDieOtherUnit", [
    "ID 47 は他の味方が死亡するたびに、次の幕にパワーと忍耐を1ずつ得ます。",
    "For ID 47, each death of another ally grants 1 Strength and 1 Endurance next Scene."
  ], {
    unit: ["死亡したユニット。装備者自身と敵は対象外です。", "Unit that died. The wearer and opposing units are excluded."]
  });
  add(passive, "OnMakeBreakState", [
    "ID 48 は敵を混乱させるたびに光を1回復し、ページを1枚引きます。",
    "With ID 48, the wearer recovers 1 Light and draws a page each time they Stagger an enemy."
  ], {
    target: ["混乱させたユニット。装備者と異なる陣営の場合だけ発動します。", "Staggered unit. The effect triggers only if its faction differs from the wearer’s."]
  });
})();
