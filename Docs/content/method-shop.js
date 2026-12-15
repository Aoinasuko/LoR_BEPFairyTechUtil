(() => {
  "use strict";
  const add = window.BEPMethod;
  const menu = "BEPLibraryShop.ExMenuActions";
  add(menu, "IsAvailable", [
    "追加メニューでショップのボタンを表示できるか判定します。",
    "Checks whether the extra menu can show the Shop button."
  ], {}, [
    "ショップの初期化が完了し、図書館画面（`UIPhase.Sephirah`）を表示中で、ショップが開いていなければ `true`。それ以外は `false`。",
    "Returns `true` when the Shop module is ready, the Library UI is in `UIPhase.Sephirah` and the shop is closed. Otherwise returns `false`."
  ]);
  add(menu, "OpenShop", [
    "`IsAvailable()` が `true` で、ほかのポップアップも開いていなければ、現在の階を維持したままショップを開きます。条件を満たさない場合は何も変更しません。",
    "Opens the shop over the current Library floor if `IsAvailable()` returns `true` and no other popup is open. Otherwise leaves the screen unchanged."
  ], {});

  // The bundled scripts override the same callbacks with the same argument roles.
  const attacker = ["攻撃元のユニット。攻撃元がない場合は `null`。", "The attacking unit, or `null` if the damage has no attacker."];
  const opponent = ["マッチの相手。特定できない場合は `null`。", "The opposing unit in the clash, or `null` if unavailable."];
  const args = {
    OnReceptionStart: {},
    OnWaveStart: {},
    OnRoundStart: {},
    OnUsePage: {
      page: ["装備者が使用したバトルページと対象の情報。元のコストは `page.card.GetOriginCost()` で確認できます。",
        "Play data for the Combat Page used by the wearer. Read its original cost with `page.card.GetOriginCost()`."]
    },
    BeforeRollDice: {
      die: ["装備者がこれから振るダイス。種類は `Detail`、使用中のページは `card` で参照します。",
        "The die the wearer is about to roll. Its `Detail` identifies the die type and `card` gives the current play."]
    },
    OnHit: {
      die: ["攻撃が的中したダイス。", "The die that landed the hit."],
      target: ["攻撃が実際に当たったユニット。広域攻撃では対象ごとに渡されます。特定できなければ `null`。",
        "The unit hit, or `null` if unresolved. A Mass Attack reports each victim separately."]
    },
    OnClashWin: {
      die: ["装備者がマッチに勝ったダイス。", "The wearer's die that won the clash."],
      target: opponent
    },
    OnClashLose: {
      die: ["装備者がマッチに負けたダイス。", "The wearer's die that lost the clash."],
      target: opponent
    },
    OnDiscard: {
      page: ["能力で捨てたバトルページ。複数枚を同時に捨てた場合も1枚ずつ渡されます。",
        "The Combat Page discarded by an ability. A multi-page discard passes each page separately."]
    },
    OnTakeDamage: {
      attacker,
      damage: ["装備者が実際に失った体力。小数点以下は切り上げます。", "The wearer's actual HP loss, rounded up to an integer."]
    },
    ModifyIncomingAttack: {
      attacker,
      damage: ["ゲーム本体が計算を行う前の正の攻撃ダメージ。", "Positive incoming attack damage before the game's damage calculation."]
    },
    GetMaxHpBonus: {
      wearer: ["装備者のユニットデータ。この照会では `Owner` が設定されていないため、こちらを参照します。",
        "Unit data for the wearer. Read this argument because `Owner` is unbound during this query."]
    }
  };

  function hook(name, ja, en, result) {
    add("BEPLibraryShop.AccessoryEffect", name, [ja, en], args[name], result);
  }

  hook("OnReceptionStart",
    "装備者がその接待で初めてこの装備品を付けて登場したときに1回だけ呼ばれます。接待中に引き継ぐ状態の初期化に使います。",
    "Runs once when the wearer first appears with this accessory in a reception. Initialize state that should persist across Acts here.");
  hook("OnWaveStart",
    "各舞台で装備者が最初に参加したときに呼ばれます。増援なら登場時に呼ばれ、初参加の舞台では `OnReceptionStart` の後に実行されます。",
    "Runs when the wearer first participates in each Act, including on arrival as reinforcement. On first deployment it follows `OnReceptionStart`.");
  hook("OnRoundStart",
    "各幕の開始時に、装備者が生存していれば呼ばれます。幕ごとの発動回数をリセットする処理などに使います。",
    "Runs at the start of each Scene while the wearer is alive. Use it to reset counters that apply for one Scene.");
  hook("OnUsePage",
    "装備者がバトルページを使用すると呼ばれます。`isKeepedCard` が有効なページは対象外です。",
    "Runs when the wearer uses a Combat Page. Plays marked `isKeepedCard` are skipped.");
  hook("BeforeRollDice",
    "装備者がダイスを振る直前に呼ばれます。そのダイスに威力やダメージの補正を加えるには `die.ApplyDiceStatBonus` を使います。",
    "Runs just before the wearer rolls a die. Use `die.ApplyDiceStatBonus` to adjust its Power or damage.");
  hook("OnHit",
    "装備者の攻撃が的中すると呼ばれます。対象変更や追加攻撃がある場合は、ページの元の対象と `target` が異なることがあります。",
    "Runs on a successful attack. Redirection or additional hits can make `target` different from the page's original target.");
  hook("OnClashWin",
    "装備者が攻撃ダイスまたは守備ダイスでマッチに勝つと呼ばれます。",
    "Runs when the wearer wins a clash with an offensive or defensive die.");
  hook("OnClashLose",
    "装備者がマッチに負けると呼ばれます。敗北したダイスや相手に応じた処理に使います。",
    "Runs when the wearer loses a clash. Use the losing die or the opponent to determine the effect.");
  hook("OnDiscard",
    "装備者が能力でバトルページを捨てた後、捨てたページ1枚につき1回呼ばれます。",
    "Runs once per Combat Page after an ability makes the wearer discard pages.");
  hook("OnTakeDamage",
    "攻撃や状態異常で実際に体力が減り、装備者が生き残った場合に呼ばれます。体力の判定にはダメージ後の値を使えます。",
    "Runs when the wearer loses HP to an attack or another source such as a status effect and survives. HP checks see the remaining health.");
  hook("ModifyIncomingAttack",
    "装備者が受ける攻撃ダメージをゲーム本体の計算前に調整します。状態異常によるダメージは対象外です。",
    "Adjusts incoming attack damage before the game calculates HP loss. This hook excludes status damage.",
    ["計算に渡す基礎ダメージ。既定では `damage` を返し、負の戻り値は呼び出し側で0に補正されます。",
      "Base damage for the game to process. The default is `damage`. The caller clamps negative results to zero."]);
  hook("GetMaxHpBonus",
    "開始時の体力と最大体力に加える値を計算します。戦闘用とは別のインスタンスで繰り返し呼ばれるため、状態を変更せずに値を返してください。",
    "Computes the bonus to starting and maximum HP. The game can query a separate instance repeatedly, so return the value without changing state.",
    ["体力への加算値。既定は0。補正後の体力は1以上に保たれます。",
      "The amount to add, defaulting to 0. The resulting HP value has a minimum of 1."]);

  // Each record below describes a single override, not the entire accessory.
  function item(id, ja, en, ...effects) {
    for (const [name, effectJa, effectEn, result] of effects) {
      add("BEPLibraryShop.BEPAccessories_" + id, name,
        ["「" + ja + "」は" + effectJa, "“" + en + "” " + effectEn], args[name], result);
    }
  }

  function roll(ja, en) { return ["BeforeRollDice", ja, en]; }
  function win(ja, en) { return ["OnClashWin", ja, en]; }
  function hit(ja, en) { return ["OnHit", ja, en]; }
  function use(ja, en) { return ["OnUsePage", ja, en]; }
  function discard(ja, en) { return ["OnDiscard", ja, en]; }
  function start(ja, en) { return ["OnRoundStart", ja, en]; }

  function hp(amount) {
    return ["GetMaxHpBonus", "装備者の初期体力と最大体力をそれぞれ" + amount + "増やします。",
      "adds " + amount + " to both starting and maximum HP.",
      ["装備者にかかわらず常に " + amount + "。", "Always returns " + amount + " for any wearer."]];
  }

  function reduce(amount, limit) {
    return ["ModifyIncomingAttack", "各幕" + limit + "回まで、受ける攻撃の基礎ダメージを" + amount + "軽減します。",
      "reduces the base damage of the first " + (limit === 1 ? "attack" : "two attacks") + " received each Scene by " + amount + ".",
      ["軽減時は `damage` から" + amount + "を引いた値（最低0）。上限に達した後は `damage`。",
        "Returns `damage` minus " + amount + ", with a minimum of 0. After the limit it returns `damage` unchanged."]];
  }

  function slashBleed(amount) {
    return hit("各幕2回まで、斬撃が的中すると相手に次の幕の出血" + amount + "を付与します。",
      "inflicts " + amount + " Bleed next Scene on a Slash hit, up to twice per Scene.");
  }

  function burn(amount, limit) {
    return hit("各幕" + limit + "回まで、攻撃が的中するとその場で相手に火傷" + amount + "を付与します。",
      "immediately inflicts " + amount + " Burn on a successful hit, " + (limit === 1 ? "once" : "up to twice") + " per Scene.");
  }

  function smoke(amount) {
    return hit("各幕で最初に攻撃が的中すると、その場で相手に煙" + amount + "を付与します。",
      "immediately inflicts " + amount + " Smoke on the first hit each Scene.");
  }

  item(101, "路地裏の革巻き", "Backstreet Grip",
    roll("各幕で最初に振る斬撃ダイスの与ダメージを1増やします。",
      "adds 1 damage to the first Slash die rolled each Scene."));
  item(102, "見習いの靴紐", "Rookie’s Laces",
    roll("各幕で最初に振る回避ダイスの威力を1増やします。",
      "adds 1 Power to the first Evade die rolled each Scene."));
  item(103, "鉄皮の継ぎ板", "Ironhide Patch", reduce(1, 1));
  item(104, "鉤の研ぎ石", "Hook Whetstone",
    hit("斬撃が的中するたびに30%の確率で相手に次の幕の出血1を付与します。各幕で1回成功するまで判定します。",
      "has a 30% chance on each Slash hit to inflict 1 Bleed next Scene. Rolls stop after the first success each Scene."));
  item(105, "事務所の鉛筆", "Office Pencil",
    ["OnReceptionStart", "接待で装備者が初めて登場したときにページを1枚引きます。",
      "draws 1 page when the wearer first enters the reception."]);
  item(106, "ネズミの包帯", "Rats’ Bandage",
    win("各幕で回避ダイスによるマッチに初めて勝つと、装備者の体力を2回復します。",
      "restores 2 HP on the first clash won with an Evade die each Scene."));
  item(107, "替えの銅線", "Spare Copper Wire",
    roll("各幕で最初に振る打撃ダイスの混乱ダメージを3増やします。",
      "adds 3 Stagger damage to the first Blunt die rolled each Scene."));
  item(108, "先達の腕章", "Veteran’s Armband",
    win("各幕で最初にマッチに勝つと、装備者に次の幕のパワー1を付与します。",
      "grants the wearer 1 Strength next Scene on the first clash won each Scene."));
  item(109, "返しの鉤爪", "Barbed Hook", slashBleed(2));
  item(110, "裏路地の命綱", "Backstreet Lifeline", hp(5),
    ["OnTakeDamage", "被ダメージ後に装備者が生存し、残り体力が最大体力の50%以下なら、各幕1回まで体力を2回復します。",
      "restores 2 HP once per Scene if the wearer survives damage with 50% HP or less."]);
  item(111, "鋼鉄兄弟の蓄電器", "Brotherhood Capacitor",
    roll("各幕で最初に振る打撃ダイスの混乱ダメージを4増やします。",
      "adds 4 Stagger damage to the first Blunt die rolled each Scene."),
    win("各幕で打撃ダイスによるマッチに初めて勝つと、相手に次の幕の麻痺1を付与します。",
      "inflicts 1 Paralysis next Scene on the first clash won with a Blunt die each Scene."));

  item(201, "街灯の留め金", "Streetlight Clasp",
    roll("各幕で最初に振る防御ダイスの威力を1増やします。",
      "adds 1 Power to the first Block die rolled each Scene."));
  item(202, "調理台の布巾", "Cook’s Towel",
    hit("各幕2回まで、貫通が的中すると装備者の体力を1回復します。",
      "restores 1 HP on a Pierce hit, up to twice per Scene."));
  item(203, "くすぶる芯", "Smoldering Wick",
    hit("攻撃が的中するたびに40%の確率で相手に即座に火傷1を付与します。各幕で2回成功するまで判定します。",
      "has a 40% chance on each hit to immediately inflict 1 Burn. Rolls stop after two successes each Scene."));
  item(204, "資料綴じ", "Case File Binder",
    win("各幕で最初にマッチに勝つと、装備者の混乱抵抗値を2回復します。",
      "restores 2 Stagger Resist on the first clash won each Scene."));
  item(205, "生皮の前掛け", "Rawhide Apron", hp(4));
  item(206, "街灯の反射板", "Lamplight Reflector",
    win("各幕で防御ダイスによるマッチに初めて勝つと、装備者の光を1回復します。",
      "restores 1 Light on the first clash won with a Block die each Scene."));
  item(207, "骨断ちの柄", "Bonecleaver Hilt",
    roll("相手の出血が1以上なら、各幕1回まで打撃ダイスの与ダメージを3増やします。",
      "adds 3 damage to a Blunt die against a target with at least 1 Bleed, once per Scene."));
  item(208, "ガソリン染みの手袋", "Fuel-Soaked Gloves",
    hit("各幕2回まで、打撃が的中するとその場で相手に火傷2を付与します。",
      "immediately inflicts 2 Burn on a Blunt hit, up to twice per Scene."));
  item(209, "仕込み用の革砥", "Butcher’s Strop",
    hit("各幕で最初に攻撃が的中すると、相手に次の幕の出血2を付与します。",
      "inflicts 2 Bleed next Scene on the first hit each Scene."),
    roll("相手の出血が2以上なら、各幕1回まで攻撃または防御ダイスの混乱ダメージを3増やします。",
      "adds 3 Stagger damage to an offensive or Block die against a target with at least 2 Bleed, once per Scene."));
  item(210, "路灯守の徽章", "Lamplighter’s Badge",
    win("防御ダイスでマッチに勝つと次の幕に忍耐1を得ます。回避ダイスで勝つとページを1枚引きます。各幕にそれぞれ1回まで発動します。",
      "grants 1 Endurance next Scene on a Block clash win and draws 1 page on an Evade clash win. Each effect triggers once per Scene."));
  item(211, "肉詰めパイの焼き型", "Meat Pie Tin",
    hit("出血が1以上の相手に攻撃が的中すると、各幕2回まで装備者の体力を3回復します。",
      "restores 3 HP when hitting a target with at least 1 Bleed, up to twice per Scene."),
    roll("相手の出血が3以上なら、各幕1回まで攻撃ダイスの与ダメージを4増やします。",
      "adds 4 damage to an offensive die against a target with at least 3 Bleed, once per Scene."));

  item(301, "ツヴァイの当て革", "Zwei Guard Patch",
    win("各幕で防御ダイスによるマッチに初めて勝つと、装備者の混乱抵抗値を2回復します。",
      "restores 2 Stagger Resist on the first clash won with a Block die each Scene."));
  item(302, "奥歯の小銭入れ", "Molar Coin Purse",
    use("元のコストが1以下のページを使用すると、各幕1回まで混乱抵抗値を2回復します。",
      "restores 2 Stagger Resist on using a page with an original cost of 1 or less, once per Scene."));
  item(303, "拳を包む布", "Knuckle Wrap",
    roll("各幕で最初に振る打撃ダイスの与ダメージを2増やします。",
      "adds 2 damage to the first Blunt die rolled each Scene."));
  item(304, "夜警の笛", "Night Watch Whistle",
    win("各幕で防御ダイスによるマッチに初めて勝つと、装備者に次の幕のクイック1を付与します。",
      "grants 1 Haste next Scene on the first clash won with a Block die each Scene."));
  item(305, "犬牙の指輪", "Houndstooth Ring",
    roll("各幕2回まで、マッチで振る打撃ダイスの威力を1増やします。",
      "gives Blunt dice 1 Power in a clash, up to twice per Scene."));
  item(306, "請負の伝票", "Job Docket",
    discard("各幕で能力によって初めてページを捨てたとき、装備者の光を1回復します。",
      "restores 1 Light for the first page discarded by an ability each Scene."));
  item(307, "護衛の肩章", "Escort’s Epaulet",
    win("各幕で防御ダイスによるマッチに初めて勝つと、装備者に次の幕の保護2を付与します。",
      "grants 2 Protection next Scene on the first clash won with a Block die each Scene."));
  item(308, "懐の切り札", "Ace in the Sleeve",
    discard("各幕で能力によって初めてページを捨てたとき、ページを1枚引き、混乱抵抗値を3回復します。",
      "draws 1 page and restores 3 Stagger Resist for the first page discarded by an ability each Scene."));
  item(309, "野犬の首輪", "Stray Dog Collar",
    roll("各幕1回まで、元のコストが2以上のページの打撃ダイスの混乱ダメージを6増やします。",
      "adds 6 Stagger damage to a Blunt die on a page with an original cost of at least 2, once per Scene."));
  item(310, "南部支部の盾章", "Southern Branch Shield", reduce(4, 2),
    win("各幕で防御ダイスによるマッチに初めて勝つと、装備者に次の幕の忍耐2を付与します。",
      "grants 2 Endurance next Scene on the first clash won with a Block die each Scene."));
  item(311, "奥歯の予備工具箱", "Molar Spare Toolkit",
    discard("能力でページを1枚捨てるたびに、各幕2回まで1枚引きます。各幕の1枚目では次の幕にパワー1も得ます。",
      "draws 1 page for each of the first two pages discarded by abilities each Scene. The first also grants 1 Strength next Scene."));

  item(401, "照準器の小ねじ", "Sight Adjustment Screw",
    roll("各幕1回まで、遠距離ページ（`CardRange.Far`）の攻撃ダイスの与ダメージを2増やします。",
      "adds 2 damage to an offensive die on a Ranged page (`CardRange.Far`), once per Scene."));
  item(402, "楔の石突", "Spear Ferrule",
    roll("各幕2回まで貫通ダイスの威力を1増やします。",
      "gives Pierce dice 1 Power, up to twice per Scene."));
  item(403, "夜明けの熾火", "Ember of Dawn", burn(2, 1));
  item(404, "視線の試験端子", "Gaze Test Contact",
    hit("各幕2回まで、打撃が的中すると相手に次の幕の麻痺1を付与します。",
      "inflicts 1 Paralysis next Scene on a Blunt hit, up to twice per Scene."));
  item(405, "黒雲の刀緒", "Kurokumo Sword Knot", slashBleed(3));
  item(406, "楽師の音叉", "Musician’s Tuning Fork",
    win("各幕2回まで、マッチに勝つと相手に次の幕の虚弱1を付与します。",
      "inflicts 1 Feeble next Scene on winning a clash, up to twice per Scene."));
  item(407, "仕立屋の縫い針", "Tailor’s Needle",
    hit("各幕で最初に貫通が的中すると、装備者の体力を3回復します。",
      "restores 3 HP on the first Pierce hit each Scene."));
  item(408, "終止符の照星", "Full-Stop Front Sight",
    roll("各幕2回まで、遠距離ページ（`CardRange.Far`）のダイスの威力を2増やします。さらに各幕1回、遠距離ページの攻撃ダイスの与ダメージを3増やします。",
      "gives dice on Ranged pages (`CardRange.Far`) 2 Power up to twice per Scene. It also adds 3 damage to a Ranged page's offensive die once per Scene."));
  item(409, "焔の刻印環", "Ember Signet", burn(2, 2),
    roll("相手の火傷が3以上なら、各幕1回まで攻撃または防御ダイスの混乱ダメージを5増やします。",
      "adds 5 Stagger damage to an offensive or Block die against a target with at least 3 Burn, once per Scene."));
  item(410, "楔の槍穂飾り", "Wedged Spear Pennon",
    roll("各幕3回まで貫通ダイスの威力を2増やします。",
      "gives Pierce dice 2 Power, up to three times per Scene."),
    win("各幕で貫通ダイスによるマッチに初めて勝つと、装備者の光を1回復します。",
      "restores 1 Light on the first clash won with a Pierce die each Scene."));
  item(411, "墨染めの鞘", "Ink-Dark Scabbard", slashBleed(3),
    roll("相手の出血が3以上なら、各幕1回まで斬撃ダイスの与ダメージを6増やします。",
      "adds 6 damage to a Slash die against a target with at least 3 Bleed, once per Scene."));

  item(501, "シ協会の止血帯", "Shi Tourniquet",
    roll("装備者の残り体力が50%以下なら、各幕3回までダイスの威力を1増やします。",
      "gives dice 1 Power while the wearer has 50% HP or less, up to three times per Scene."));
  item(502, "人形の手首軸", "Puppet Wrist Axle",
    roll("各幕1回まで、元のコストが2以上のページの打撃ダイスの威力を2増やします。",
      "gives a Blunt die 2 Power on a page with an original cost of at least 2, once per Scene."));
  item(503, "煙管の掃除針", "Pipe Pick", smoke(2));
  item(504, "掃除屋の濾過布", "Sweeper Filter Cloth",
    hit("各幕で最初に攻撃が的中すると、装備者の体力を2回復します。",
      "restores 2 HP on the first hit each Scene."));
  item(505, "列車の予備端子", "Train Car Contact",
    use("ページを使用すると、その場で装備者に充電2を付与します。各幕2回まで発動します。",
      "immediately grants 2 Charge when the wearer uses a page, up to twice per Scene."));
  item(506, "伝令の封蝋", "Proselyte’s Seal",
    use("装備者のデッキが「唯一」なら、各幕で最初にページを使用したときに1枚引きます。",
      "draws 1 page on the first page use each Scene with a Singleton deck."));
  item(507, "曲芸師の投げ輪", "Juggler’s Hoop",
    discard("能力でページを1枚捨てるたびに、各幕2回まで装備者に次の幕のクイック1を付与します。",
      "grants 1 Haste next Scene for each page discarded by an ability, up to twice per Scene."));
  item(508, "香炉の吸い口", "Censer Mouthpiece",
    roll("相手の煙が4以上なら、各幕2回まで攻撃ダイスの与ダメージを6増やします。",
      "adds 6 damage to offensive dice against a target with at least 4 Smoke, up to twice per Scene."));
  item(509, "次元跳躍の整流器", "Dimensional Rectifier",
    roll("装備者の充電が5以上なら、各幕3回までダイスの威力を2増やします。充電は消費しません。",
      "gives dice 2 Power at 5 or more Charge, up to three times per Scene. This consumes no Charge."),
    use("装備者の充電が5以上のときにページを使用すると、各幕1回まで光を1回復します。",
      "restores 1 Light when the wearer has at least 5 Charge and uses a page, once per Scene."));
  item(510, "深夜勤務の白い腕章", "White Night-Shift Armband",
    roll("装備者の残り体力が50%以下なら、各幕2回までダイスの威力を3増やします。",
      "gives dice 3 Power while the wearer has 50% HP or less, up to twice per Scene."),
    win("装備者の残り体力が25%以下でマッチに勝つと、各幕1回まで体力を5回復します。",
      "restores 5 HP on winning a clash with 25% HP or less, once per Scene."));
  item(511, "唯一の指令書入れ", "Prescript Folio",
    roll("装備者のデッキが「唯一」なら、各幕3回までダイスの威力を2増やします。",
      "gives dice 2 Power with a Singleton deck, up to three times per Scene."),
    use("装備者のデッキが「唯一」で、元のコストが3以上のページを使用すると、各幕1回までページを2枚引きます。",
      "draws 2 pages once per Scene when the wearer has a Singleton deck and plays a page with an original cost of at least 3."));

  item(601, "親指の弾倉ばね", "Thumb Magazine Spring",
    discard("能力でページを1枚捨てるたびに、各幕2回まで装備者の光を1回復します。",
      "restores 1 Light per page discarded by an ability, up to twice per Scene."));
  item(602, "リウの旗紐", "Liu Banner Cord",
    hit("装備者の感情レベルが2以上で攻撃が的中すると、各幕1回までその場で相手に火傷3を付与します。",
      "immediately inflicts 3 Burn on hit at Emotion Level 2 or higher, once per Scene."));
  item(603, "杖の絶縁輪", "Cane Insulating Ring",
    use("元のコストが1以下のページを使用すると、各幕1回までその場で充電3を得ます。",
      "immediately grants 3 Charge on using a page with an original cost of 1 or less, once per Scene."));
  item(604, "煙工房の止め弁", "Smoke Workshop Stopcock", smoke(3));
  item(605, "草食みの携行飼料", "Grazer’s Field Ration",
    start("各幕の開始時に装備者に充電4を付与します。",
      "grants the wearer 4 Charge at the start of every Scene."));
  item(606, "代行者の封印鍵", "Proxy’s Seal Key",
    win("装備者のデッキが「唯一」なら、マッチに勝つと各幕2回までページを1枚引きます。",
      "draws 1 page on winning a clash with a Singleton deck, up to twice per Scene."));
  item(607, "蛇の鍔", "Serpent Guard",
    roll("各幕2回まで、マッチで振る防御ダイスの威力を2増やします。",
      "gives Block dice 2 Power in a clash, up to twice per Scene."));
  item(608, "赤い霧の手甲", "Red Mist Gauntlet",
    roll("各幕1回まで、元のコストが3以上のページの攻撃ダイスの与ダメージを10増やします。",
      "adds 10 damage to an offensive die on a page with an original cost of at least 3, once per Scene."));
  item(609, "感情を綴る飾緒", "Cord of Fervor",
    start("幕の開始時に装備者の感情レベルが3以上なら、その幕にパワー2を付与します。",
      "grants 2 Strength for the current Scene if the wearer begins it at Emotion Level 3 or higher."),
    hit("装備者の感情レベルが3以上で攻撃が的中すると、各幕2回までその場で相手に火傷3を付与します。",
      "immediately inflicts 3 Burn on hit at Emotion Level 3 or higher, up to twice per Scene."));
  item(610, "四群の蓄電背嚢", "Fourth Pack Capacitor",
    roll("装備者の充電が8以上なら各幕3回までダイスの威力を3増やします。充電が10以上なら、さらに各幕1回まで攻撃または防御ダイスの混乱ダメージを8増やします。",
      "gives dice 3 Power at 8 or more Charge, up to three times per Scene. At 10 or more Charge it also adds 8 Stagger damage to an offensive or Block die once per Scene."));
  item(611, "紫の蛇の牙飾り", "Violet Fang Pendant",
    hit("各幕2回まで、貫通が的中すると相手に次の幕の出血5を付与します。",
      "inflicts 5 Bleed next Scene on a Pierce hit, up to twice per Scene."),
    roll("相手の出血が5以上なら、各幕1回まで貫通ダイスの与ダメージを10増やします。",
      "adds 10 damage to a Pierce die against a target with at least 5 Bleed, once per Scene."));

  item(701, "ハナの組紐", "Hana Braid",
    roll("マッチでダイスを振るたびに、そのダイスの威力を1増やします。幕ごとの回数制限はありません。",
      "gives every die rolled in a clash 1 Power, with no per-Scene limit."));
  item(702, "四卦の護符入れ", "Trigram Pouch",
    use("元のコストが3以上のページを使用すると、各幕1回まで光を1回復します。",
      "restores 1 Light on using a page with an original cost of at least 3, once per Scene."));
  item(703, "残像の靴金", "Afterimage Heel Plate",
    win("各幕2回まで、回避ダイスでマッチに勝つと装備者の混乱抵抗値を3回復します。",
      "restores 3 Stagger Resist on winning a clash with an Evade die, up to twice per Scene."));
  item(704, "黒手袋の留め釦", "Black Glove Fastener",
    use("元のコストが3以上のページを使用すると、各幕1回までページを1枚引きます。",
      "draws 1 page on using a page with an original cost of at least 3, once per Scene."));
  item(705, "歯車の給油瓶", "Gear Oil Flask", smoke(4));
  item(706, "四卦の結び目", "Fourfold Knot",
    start("偶数幕の開始時に、装備者にその幕の忍耐2とパワー2を付与します。",
      "grants 2 Endurance and 2 Strength at the start of every even-numbered Scene. Both last for that Scene."));
  item(707, "肉切り人の鉄串", "Carver’s Skewer", slashBleed(4));
  item(708, "人形師の指ぬき", "Puppeteer’s Thimble",
    roll("各幕で最初に振る打撃ダイスの混乱ダメージを10増やします。",
      "adds 10 Stagger damage to the first Blunt die rolled each Scene."),
    win("各幕で防御ダイスによるマッチに初めて勝つと、装備者の混乱抵抗値を3回復します。",
      "restores 3 Stagger Resist on the first clash won with a Block die each Scene."));
  item(709, "炎の芯金", "Wick of Tempered Steel", burn(4, 2),
    roll("相手の火傷が5以上なら、各幕1回まで攻撃ダイスの与ダメージを8増やします。",
      "adds 8 damage to an offensive die against a target with at least 5 Burn, once per Scene."));
  item(710, "ハナの朱印", "Hana Vermilion Seal",
    roll("装備者の感情レベルが2以上なら、各幕3回までマッチで振るダイスの威力を3増やします。",
      "gives dice 3 Power in clashes at Emotion Level 2 or higher, up to three times per Scene."),
    win("感情レベルにかかわらず、マッチに勝つと各幕2回まで光を1回復します。",
      "restores 1 Light on winning a clash at any Emotion Level, up to twice per Scene."));
  item(711, "残響の調律鍵", "Reverberant Tuning Key",
    roll("相手の振動が1以上なら各幕3回までダイスの威力を3増やします。振動が4以上なら、さらに各幕1回まで攻撃ダイスの与ダメージを12増やします。",
      "gives dice 3 Power against a target with at least 1 Vibration, up to three times per Scene. At 4 or more Vibration it also adds 12 damage to an offensive die once per Scene."));

  item(801, "黒い沈黙の手首帯", "Black Silence Wristband",
    roll("各幕2回まで、元のコストが3以上のページで振るダイスの威力を2増やします。",
      "gives dice 2 Power on pages with an original cost of at least 3, up to twice per Scene."));
  item(802, "指揮台の拍子木", "Conductor’s Clapper",
    start("各幕の開始時に、装備者にその幕のクイック2を付与します。",
      "grants 2 Haste for the current Scene at the start of every Scene."));
  item(803, "人狼の踵鉄", "Wolf’s Heel Iron",
    hit("各幕2回まで、攻撃が的中すると装備者の混乱抵抗値を3回復します。",
      "restores 3 Stagger Resist on a successful hit, up to twice per Scene."));
  item(804, "泣く子の燃えさし", "Cinder of the Crying Children", burn(3, 2));
  item(805, "血染めのカフス", "Bloodstained Cuff",
    hit("出血が3以上の相手に攻撃が的中すると、各幕2回まで装備者の体力を5回復します。",
      "restores 5 HP when hitting a target with at least 3 Bleed, up to twice per Scene."));
  item(806, "歯車仕掛けの留め針", "Clockwork Brooch",
    roll("相手の煙が5以上なら、各幕3回までダイスの威力を2増やします。",
      "gives dice 2 Power against a target with at least 5 Smoke, up to three times per Scene."));
  item(807, "道化の曲芸玉", "Clown’s Juggling Ball",
    ["OnClashLose", "マッチに負けるたびに、各幕2回までページを1枚引きます。各幕の最初の敗北では混乱抵抗値も3回復します。",
      "draws 1 page on each of the first two clash losses per Scene. The first loss also restores 3 Stagger Resist."]);
  item(808, "操り手の糸巻き", "Puppeteer’s Bobbin",
    roll("各幕で最初に振る打撃ダイスの混乱ダメージを12増やします。これとは別に各幕2回まで防御ダイスの威力を2増やします。",
      "adds 12 Stagger damage to the first Blunt die each Scene. It also gives Block dice 2 Power up to twice per Scene."));
  item(809, "残響の共鳴箱", "Reverberating Soundbox",
    roll("相手の振動が3以上なら、各幕1回まで攻撃または防御ダイスの混乱ダメージを15増やします。",
      "adds 15 Stagger damage to an offensive or Block die against a target with at least 3 Vibration, once per Scene."),
    win("振動が1以上の相手とのマッチに勝つと、各幕1回まで装備者の光を1回復します。",
      "restores 1 Light on winning a clash against a target with at least 1 Vibration, once per Scene."));
  item(810, "黄昏の調理鋏", "Twilight Kitchen Shears", slashBleed(5),
    roll("相手の出血が8以上なら、各幕1回まで攻撃ダイスの与ダメージを20増やします。",
      "adds 20 damage to an offensive die against a target with at least 8 Bleed, once per Scene."));
  item(811, "終演の契約印", "Finale Contract Seal",
    roll("元のコストが3以上のページに適用されます。感情レベル3以上で各幕3回までダイスの威力を4増やし、感情レベル4以上でさらに各幕1回まで攻撃または防御ダイスの混乱ダメージを24増やします。",
      "affects pages with an original cost of at least 3. At Emotion Level 3 or higher, dice gain 4 Power up to three times per Scene. At level 4 or higher, one offensive or Block die also gains 24 Stagger damage per Scene."));
})();
