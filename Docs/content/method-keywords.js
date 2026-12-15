// ExtraDice, ExtraHand and ExtraKeyword method notes. Each pair is Japanese, then English.
(() => {
  "use strict";
  const add = window.BEPMethod;
  const forType = name => (...args) => add("BEPKeywordSet." + name, ...args);
  const dice = forType("DiceUtilities");
  const keyword = forType("Keyword_Utilities");

  const die = ["対象の戦闘ダイス。", "The battle die to inspect."];
  const play = ["今回の使用に対応するバトルページ。", "The combat page for this play."];
  const diceIndex = ["ページ上の印刷順。先頭は 0 です。", "Printed position on the page, starting at 0."];
  const coinPower = ["表が出たときの符号付き補正値。0 も指定できます。", "Signed adjustment on heads. Zero is valid."];
  const resonance = ["`true` で共鳴コイン、`false` で通常のコインにします。", "Use `true` for a Resonance Coin or `false` for an ordinary coin."];
  const rollArgs = {
    die: ["この効果を持つダイス。振り直しでも同じ効果が呼ばれます。", "The die carrying this effect. Rerolls invoke the effect again."],
    power: ["ダイスの `BEPExtraDicePower`。省略時は定義の `Power` を使います。", "`BEPExtraDicePower` on this die, falling back to the definition’s `Power`."]
  };
  const baseDie = forType("BEPExtraDice_Base");
  baseDie("BeforeRollDice", ["ダイスを振る前、通常のダイス能力が動く直前に呼ばれます。同じ定義のダイスは効果のインスタンスを共有します。", "Runs just before the native pre-roll abilities. Dice with the same definition share the effect instance."], rollArgs);
  baseDie("AfterRollDice", ["RollDice の終了後に出目を参照したり、追加処理を実行したりできます。", "Inspect the result or apply additional effects after RollDice finishes."], rollArgs);
  forType("BEPExtraDice_Linked")("BeforeRollDice", ["実戦でこのダイスの能力を陣営内に共有し、同じ幕に他の連結ダイスが共有した能力を複製します。借りた能力は再共有しません。", "Share this die’s abilities with its side and copy those shared by other Linked dice this Scene. Borrowed abilities are excluded from sharing."], {
    die: ["現在の戦闘処理に参加している連結ダイス。", "The Linked die in the current battle action."],
    power: ["連結の処理では使用しません。", "Unused by the Linked effect."]
  });
  dice("TryGetCoinResult", ["このダイスで最後に記録したコイントスの結果を読み取ります。増減値が 0 でも表になるため、表裏は heads で判定します。", "Read the last recorded flip on this die. Use heads to tell the faces apart, since a heads result can also have zero power."], {
    die, heads: ["表なら `true`。裏または記録なしなら `false`。", "True for heads. False for tails or no record."],
    delta: ["表なら共鳴ボーナスを含む増減値。裏または記録なしなら 0。", "Signed adjustment including any Resonance bonus on heads. Zero on tails or failure."]
  }, ["記録があれば `true`。ダイスが `null` または未記録なら `false`。", "True if a flip was recorded. False for a `null` die or no record."]);
  dice("TryChangeDieType", ["この接待中、指定したページのダイス種別を変更します。同じ ID の別のページは変わりません。すでに振った現在のダイスには次のロールから反映します。", "Change the die type on this copy for the reception. Other copies with the same ID keep their types. The current die keeps a completed roll until its next roll."], {
    page: play, diceIndex: ["印刷順の 0 始まりの番号。全ダイスを指定する場合は-1。", "Zero-based printed position, or -1 for every die."],
    type: ["変更先の `ExtraDieType`。Normal で追加種別を解除します。", "Target `ExtraDieType`. Use Normal to clear the extra type."],
    coinPower, resonance: ["共鳴コインにする場合のみ `true`。Coin 以外では `false` にします。", "True selects a Resonance Coin. Use `false` for all types except Coin."]
  }, ["指定を適用できれば `true`。ページが無効、破壊済み、保持用の場合や、番号・種別・対象の組み合わせが無効なら `false`。", "True if accepted. False for a missing, destroyed or kept page, an invalid index or an incompatible type or die."]);
  dice("IsVoidDie", ["現在のダイス定義に虚無の印があるか調べます。", "Check the current die definition for the Void marker."], {die}, ["虚無ダイスなら `true`。ダイスや定義が `null` なら `false`。", "True for a Void die. False for a missing die or definition."]);
  forType("IResonanceListener")("OnResonanceEvent", ["ページ能力、コインのダイス能力、装着中のパッシブで共鳴イベントを受け取ります。Base と `ExtraDice` の両方を参照します。", "Implement this on a page ability, coin die ability or equipped passive to receive Resonance events. Reference both Base and `ExtraDice`."], {
    context: ["発生時点、使用ページ、ダイス、使用者、対象、陣営の共鳴値。ページ使用時は Die が `null` の場合があります。", "Timing, page, die, owner, target and the side’s Resonance at the event. Die can be `null` on page use."]
  });
  add("DiceCardAbility_BEPVoidClaw", "OnSucceedAttack", ["攻撃的中時、相手のマッチしたページの全ダイスを虚無にします。一方攻撃では狙った速度ダイスのページだけを対象にします。", "On hit, turn every die on the opposing page into a Void die. A one-sided attack only checks the page in the targeted Speed die slot."], {
    target: ["攻撃が的中したユニット。`null` または該当するページがなければ何もしません。", "The unit hit. A `null` target or missing eligible page has no effect."]
  });

  // Keyword_Utilities mirrors these calls through the optional ExtraDice feature.
  for (const viaKeyword of [false, true]) {
    const extension = viaKeyword ? "this " : "";
    const register = (name, summary, params, result) => {
      const method = viaKeyword ? keyword : dice;
      const fallback = !result ? ["何もしません。", "has no effect."] :
        name.startsWith("GetResonance") ? ["0 を返します。", "returns 0."] : ["`false` を返します。", "returns `false`."];
      method(name, viaKeyword ? [summary[0] + "`ExtraDice` が無効なら " + fallback[0], summary[1] + " With `ExtraDice` disabled, this " + fallback[1]] : summary, params, result);
    };
    register("TryConvertToCoin", ["今回の使用に限り、ダイスの属性と能力を保ったままコインに変換します。", "Convert a die to a coin for this play while preserving its detail and abilities."], {
      page: play, diceIndex, coinPower, resonance
    }, ["指定を受け付けると `true`。ページやダイスがない場合、破壊済みのページ、範囲外の番号、虚無ダイスでは `false`。", "True when accepted. False for a missing page or die, a destroyed page, an invalid index or a Void die."]);
    register("SetBasePower", ["このページで最初に振るコインの基礎値を今回の使用に限って設定します。", "Override the starting value of the first coin rolled in this play."], {
      page: ["使用するページ。`null` または破壊済みなら何もしません。", "The page being played. A `null` or destroyed page is ignored."],
      power: ["符号付きの基礎値。0 も明示的な指定として扱います。", "Signed starting value. Zero counts as an explicit override."]
    });
    register("TryGetBasePower", ["今回の使用で設定した基礎値を優先し、未指定ならページ定義の `BasePower` を調べます。", "Read the base power override for this play, falling back to `BasePower` on the page definition."], {
      page: ["使用中のページ。保持用ページでは定義の検索を省きます。", "The active page. A kept page skips the definition lookup."],
      power: ["見つかった基礎値。失敗時は 0。", "The configured starting value, or 0 on failure."]
    }, ["0 を含む設定値があれば `true`。未設定またはページが `null` なら `false`。", "True for any configured value, including zero. False if unset or the page is `null`."]);
    register("IsNonStandardDie", ["反撃ダイス、独自の種別や属性、追加ダイス定義、外部からの登録を確認します。", "Check for a counter die, custom type or detail, extra die style or external marker."], {die}, ["いずれかに該当すれば `true`。通常の攻撃・守備ダイスや定義がない場合は `false`。", "True for any matching die. False for standard attack or defense dice and missing definitions."]);
    register("MarkNonStandardDie", ["自作ダイスを特殊ダイスとして登録します。以後、`DiceBehaviour.Copy` で複製した定義にも印が引き継がれます。", "Mark a custom die as nonstandard. Future copies made by `DiceBehaviour.Copy` inherit the marker."], {
      definition: ["登録するダイス定義。`null` は無視します。", "The die definition to mark. Null is ignored."]
    });
    const minimum = ["共鳴値の下限。この値と等しい場合も含みます。", "Minimum Resonance, inclusive."];
    for (const isPage of [true, false]) {
      const ty = extension + (isPage ? "DiceCardSelfAbilityBase" : "DiceCardAbilityBase");
      const ability = isPage ? ["イベント発生中のページ能力。同じページに紐づく子スクリプトも指定できます。", "The active page ability or a delegated child script bound to the same page."] :
        ["イベント発生中のダイス能力。同じ能力リストを共有するダイスのコピーも対象です。", "The active die ability. Native die copies sharing the same ability list also match."];
      const timing = ["照合する発生時点。`OnUse`、`OnRoll`、`OnHit`、`OnClashWin`、`OnClashLose` のいずれか。", "Timing to match. Use `OnUse`, `OnRoll`, `OnHit`, `OnClashWin` or `OnClashLose`."];
      register("TryGetResonanceContext(" + ty + ",Resonance_Timing,out Resonance_Context)", ["指定の能力とタイミングに一致する、実行中の共鳴イベントを取得します。", "Read the live Resonance event matching this ability and timing."], {
        ability, timing, context: ["一致したイベントのページ、ダイス、共鳴値など。失敗時は `null`。", "The matching event, including its page, die and Resonance. Null on failure."]
      }, ["処理中のイベントと一致すれば `true`。能力が `null`、タイミングが異なる、またはイベント外なら `false`。", "True for a live match. False for a `null` ability, different timing or no active event."]);
      register("HasResonance(" + ty + ",Resonance_Timing,int)", ["この能力の指定タイミングで、共鳴値が条件を満たすか調べます。", "Test Resonance during the requested callback for this ability."], {
        ability, timing, minimum: ["0 以上の下限。負数を指定すると `false` を返します。", "Inclusive lower bound. Negative thresholds are rejected."]
      }, ["イベントが一致し、共鳴値が下限以上なら `true`。それ以外は `false`。", "True if the event matches and Resonance meets the threshold. Otherwise `false`."]);
    }
    for (const byUnit of [true, false]) {
      const type = byUnit ? "BattleUnitModel" : "Faction";
      const side = byUnit ? { owner: ["陣営を調べるユニット。", "The unit whose side to query."] } : { side: ["集計対象の `Faction.Player` または `Faction.Enemy`。", "The side to query, `Faction.Player` or `Faction.Enemy`."] };
      register("GetResonance(" + type + ")", ["現在の幕に陣営全体が出した表の回数を取得します。共鳴コインの表も含みます。", "Count heads rolled by this side during the current Scene, including heads from Resonance Coins."], side, ["陣営の共鳴値。陣営を特定できない場合は 0。", "The side’s Resonance, or 0 if no valid side is available."]);
      register("HasResonance(" + type + ",int)", ["現在の幕の陣営共鳴値と指定値を比較します。", "Compare the side’s current Scene Resonance with a threshold."], {
        ...side, minimum
      }, ["有効な陣営で共鳴値が下限以上なら `true`。それ以外は `false`。", "True for a valid side with at least the required Resonance. Otherwise `false`."]);
    }
    for (const [suffix, args, summary, has] of [
      ["AtRoll", {die: ["この幕の実戦で振ったコインダイス。", "A live coin die rolled during this Scene."]},
        ["このコインを最後に振った直後の共鳴値を取得します。そのときの表も含みます。", "Read Resonance immediately after this coin’s last live flip, including its own heads."],
        ["このコインを最後に振った直後の共鳴値と下限を比較します。", "Test Resonance immediately after this coin’s last flip."]],
      ["AtEvent", {die: ["命中またはマッチの処理中で、この幕に振ったコインダイス。", "A live coin die already rolled this Scene, used in a hit or clash callback."]},
        ["命中やマッチの処理時点での陣営の共鳴値を読みます。ロール後に増えた分も含みます。", "Read the side’s current Resonance during hit or clash processing, including gains since the roll."],
        ["命中やマッチの処理時点の共鳴値と下限を比較します。", "Test the current Resonance during a hit or clash callback."]],
      ["OnUse", {page: ["実戦で使用中のページ。保持用ページは対象外です。", "A live combat page. Kept pages are excluded."]},
        ["ページ使用時、ダイスを振る前に現在の陣営共鳴値を読みます。", "Read the side’s current Resonance on page use before rolling its dice."],
        ["ページを使用する時点の共鳴値と下限を比較します。", "Test Resonance at the time of page use."]]
    ]) {
      register("TryGetResonance" + suffix, summary, {...args, value: ["該当時点の共鳴値。取得失敗時は 0。", "Resonance at that point, or 0 on failure."]},
        ["実戦の有効な対象から値を取得できれば `true`。対象外やプレビューでは `false`。", "True for a valid live reading. False for an ineligible action or preview."]);
      register("HasResonance" + suffix, has, {...args, minimum},
        ["取得できた共鳴値が下限以上なら `true`。値を取得できない場合も `false`。", "True if a valid reading meets the threshold. False if the value is unavailable or lower."]);
    }
  }

  const owner = ["このページを所有するユニット。", "The unit that owns the page."];
  const unit = ["状態を調べるユニット。", "The unit to inspect."];
  const page = ["対象のバトルページの実体。同じ ID でも別の 1 枚とは区別します。", "The specific combat page instance. Copies with the same ID are tracked separately."];
  const handId = ["手札を提供する MOD のパッケージ ID と Hand の Id をコロンで結んだ文字列。", "The providing mod’s package ID and the Hand Id separated by a colon."];
  const hand = forType("BEPExtraHand_Base");
  const waitingHand = forType("BEPExtraHand_Recollection");
  const handCatalog = forType("ExtendedHand_Catalog");
  const handRuntime = forType("ExtendedHand_Runtime");
  const drawArgs = {
    page: ["追加手札で表示するページの実体。", "The page instance being displayed in this extra hand."],
    visual: ["表示先のスロットと、変更可能な色 `Tint` と表示数値 `Number`。", "The display slot and its editable `Tint` and `Number`."]
  };
  hand("OnRoundStart", ["幕開始時、所有者のバフ処理後、手札内のページ能力より前に呼ばれます。手札が空でも実行されます。", "Runs at Scene start after the owner’s buffs and before in-hand page abilities, even for an empty hand."], {});
  hand("OnPageAdded", ["この手札にページが入ると呼ばれます。手札間の移動では移動元の `OnPageMoved` が先です。", "Runs when a page enters this hand. For transfers, the previous hand receives `OnPageMoved` first."], {page});
  hand("OnPageUsed", ["この手札からセットしたページの使用が確定して実際に使われると呼ばれます。セットの取り消しでは発生しません。", "Runs when a page assigned from this hand is actually used. Canceling its assignment does not trigger this callback."], {page});
  hand("OnPageMoved", ["この手札からページが移動または除去されたとき、移動元のスクリプトに通知します。", "Notify the source hand when a page moves out or is removed."], {page});
  hand("OnStartBattle", ["所有者の `OnStartBattle` が完了した後に、この手札の戦闘開始処理を行います。", "Run this hand’s combat-start logic after the owner’s `OnStartBattle` finishes."], {});
  hand("OnRoundEnd", ["幕終了時、通常の手札処理や一時ページの削除より前に呼ばれます。", "Runs at Scene end before normal hand processing and temporary page cleanup."], {});
  hand("OnDrawPage", ["追加手札を画面に描画するとき、ページごとに色や表示数値を変更します。再描画のたびに呼ばれます。", "Customize the tint and number whenever a page is rendered in this extra hand. Redrawing the view can invoke this repeatedly."], drawArgs);
  waitingHand("OnRoundStart", ["`ExtraKeyword` が有効な場合、幕開始時に追憶の残り幕数を 1 減らし、期限を迎えたページを戻します。", "With `ExtraKeyword` enabled, advance the Reminiscence countdown at Scene start and return pages whose wait expires."], {});
  waitingHand("OnDrawPage", ["追憶で待機中なら、戻るまでの残り幕数をページに表示します。", "Display the remaining Scene count on a page waiting in Reminiscence."], drawArgs);
  handCatalog("Find", ["登録済みの追加手札から、使用可否や表示設定を含む定義を取得します。", "Look up a registered extra hand, including its permissions and display settings."], {id: handId}, ["一致した定義。ID が `null` または未登録なら `null`。", "The matching definition, or `null` for a `null` or unknown ID."]);
  handCatalog("GetDefaultHand", ["ページの `ExtendedHand` 設定から既定の移動先を調べます。", "Read the default destination configured by the page’s `ExtendedHand` element."], {
    page: ["設定を調べるページの `LorId`。", "The `LorId` of the page definition to look up."]
  }, ["登録済みの手札 ID。設定またはページ ID がなければ `null`。", "The registered hand ID, or `null` if the route or page ID is missing."]);
  handRuntime("GetPages", ["指定した追加手札に残るページの一覧を取得します。速度ダイスにセットしたページは除外します。", "List the pages in an extra hand, excluding pages assigned to Speed dice."], {
    owner: ["手札を調べるユニット。", "The unit whose hand to inspect."], handId
  }, ["呼び出し時点のページを含む新しいリスト。該当なしなら空です。リストの編集は手札に反映されません。", "A new list of current page instances, empty if no pages match. Editing the list leaves the hand unchanged."]);
  handRuntime("GetHandId", ["指定した 1 枚が現在入っている追加手札を調べます。", "Identify the extra hand currently containing this page instance."], {owner, page}, ["追加手札の ID。通常手札、セット済み、該当なしの場合は `null`。", "The extra hand ID, or `null` for ordinary, assigned or missing pages."]);
  for (const viaKeyword of [false, true]) {
    const register = viaKeyword ? keyword : handRuntime;
    const needsHands = viaKeyword ? ["`ExtraHand` を有効にしてください。", "Enable `ExtraHand` first. "] : ["", ""];
    register(viaKeyword ? "AddToExtendedHand(BattleUnitModel,LorId,string)" : "AddNew",
      [needsHands[0] + "ページ定義から新しい 1 枚を作り、手札追加時の能力を処理して指定先に置きます。", needsHands[1] + "Create a new page, run its add-to-hand hooks and put it in the specified hand."], {
        owner: ["新しいページを受け取るユニット。", "The unit receiving the new copy."],
        pageId: ["生成するページのパッケージ ID と番号を含む `LorId`。", "The `LorId` of the page to create, including its package and numeric ID."], handId
      }, ["追加したページの実体。定義がない場合や追加を拒否された場合など、失敗時は `null`。", "The new page instance, or `null` on failure, including an unknown definition or a vetoed addition."]);
    register(viaKeyword ? "AddToExtendedHand(BattleUnitModel,BattleDiceCardModel,string)" : "MoveTo",
      [needsHands[0] + "状態を保ったままページを移します。同じ手札に再度指定しても重複しません。`ExtraKeyword` も有効なら、追憶手札への移動で待機が始まります。", needsHands[1] + "Move the same page while preserving its state. Repeated moves to the same hand do not duplicate it. With `ExtraKeyword` also enabled, moving to the Reminiscence hand starts its countdown."],
      {owner, page, handId}, ["移動先に入れば `true`。別の所有者のページ、予約中、未登録の手札、追憶からの直接移動などは `false`。", "True when accepted. False for a different owner, reserved page, unknown hand or direct transfer out of Reminiscence."]);
  }
  handRuntime("ReturnToHand", ["追加手札のページを通常手札に戻します。追加時の能力で別の手札に移動する場合があります。", "Return a page to the ordinary hand. Its add-to-hand ability can redirect it."], {owner, page},
    ["通常手札に戻れば `true`。追憶中、セット済み、焼却予約中、通常手札に残らない場合は `false`。", "True if the page remains in the ordinary hand. False for waiting, assigned, reserved-for-Incineration or redirected pages."]);

  const keyMethod = forType("BEPExtraKeyword_Base");
  const keyContext = {context: ["キーワード ID、対象ページ、所有者、選択状態、Shift の押下状態。選択中のページがカーソル下のページより優先されます。", "Keyword ID, page, owner, selection state and Shift state. A selected page takes priority over a hovered page."]};
  const keyResult = ["この入力を処理したら `true`。`false` で次のキーワードや通常の操作に処理を渡します。", "True consumes the input. False passes it to the next keyword or the usual controls."];
  keyMethod("OnTab", ["司書のページ選択中に Tab を押すと呼ばれます。同時に Shift を押した場合もこの処理が優先されます。", "Handle Tab during librarian page selection. Tab takes priority when Shift is pressed at the same time."], keyContext, keyResult);
  keyMethod("OnShift", ["司書のページ選択中に左または右 Shift を押すと呼ばれます。同じフレームで Tab か A を押すとそちらが優先されます。", "Handle either Shift key during librarian page selection. Tab or A takes priority if pressed in the same frame."], keyContext, keyResult);
  keyMethod("OnA", ["司書のページ選択中に A を押したとき、既定の焼却や択一より前に独自の処理を行います。", "Handle A during librarian page selection before the default Incineration or Choice action."], keyContext, keyResult);
  forType("ExtraKeywordContext")("GetArgument", ["ページ側の li の属性または子要素を調べ、見つからなければキーワード定義の既定値を調べます。", "Read an attribute or child of the page’s li element, then fall back to the keyword definition’s default."], {
    name: ["大文字と小文字を区別する引数名。`null` は指定できません。", "Case-sensitive argument name. Supply a non-`null` string."]
  }, ["前後の空白を除いた文字列。どちらにもなければ `null`。", "The trimmed string, or `null` if absent from both locations."]);
  forType("Incineration_Ability")("OnIncinerate", ["焼却の支払いと破棄が確定した後に呼ばれます。通常の破棄では実行されません。攻撃対象やダイスはありません。", "Runs after payment and discard for Incineration. Ordinary discards skip this callback. There is no attack target or die."], {
    owner: ["焼却を行った司書。", "The librarian who incinerated the page."], page: ["焼却されたページの実体。", "The page instance that was incinerated."]
  });
  const instant = forType("Instant_Buff");
  for (const [register, method] of [[instant, "AddNextScene"], [keyword, "AddInstantNextScene"]]) {
    register(method, ["次の幕に瞬発を付与します。重ねると追加の速度ダイス 1 個にセットできるページのコスト上限が上がります。", "Queue Instant for the next Scene. Stacks raise the page cost limit on a single extra Speed die."], {
      owner: ["瞬発を付与するユニット。バフを管理できなければ無視します。", "The recipient. Ignored if the unit has no buff manager."],
      amount: ["追加する瞬発の数。0 以下なら何もしません。", "Stacks to add. Nonpositive amounts are ignored."]
    });
  }
  instant("SpeedDiceNumAdder", ["有効な瞬発による速度ダイスの追加数を決めます。", "Determine the Speed dice added by active Instant."], {}, ["瞬発の数にかかわらず 1。", "Always 1, regardless of stack count."]);
  instant("OnRollSpeedDice", ["速度決定後、並べ替えられた速度ダイスからこの瞬発で追加した 1 個を記録します。", "Identify the Speed die granted by this buff after the roll and sort."], {});
  instant("OnRoundEndTheLast", ["幕の最後にこの瞬発を解除します。次の幕への付与予約は残ります。", "Remove this active Instant buff at Scene end. Queued stacks for the next Scene remain."], {});
  keyword("AddPoison", ["直ちに毒を付与します。すでに毒がある場合、付与が許可されていれば現在の数に加算します。", "Apply Poison immediately. If the unit already has Poison and can receive more, add to its current count."], {
    unit: ["毒を付与するユニット。バフを管理できなければ無視します。", "The recipient. Ignored if the unit has no buff manager."],
    amount: ["付与する毒の数。0 以下は無視します。", "Poison stacks to add. Nonpositive amounts are ignored."]
  });
  keyword("GetPoison", ["現在有効な毒の数を調べます。", "Read the current active Poison count."], {unit}, ["毒の数。付与されていなければ 0。", "The Poison count, or 0 if absent."]);
  for (const [name, jp, en] of [["Instant", "瞬発", "Instant"], ["Poison", "毒", "Poison"]]) {
    const caveat = name === "Instant" ? ["次の幕の予約分は含みません。", " Stacks queued for next Scene are excluded."] : ["", ""];
    keyword("Has" + name, ["現在の" + jp + "の有無を調べます。" + caveat[0], "Check for active " + en + "." + caveat[1]], {unit},
      ["1 以上あれば `true`。それ以外は `false`。", "True with at least one active stack. Otherwise `false`."]);
    keyword("Has" + name + "AtLeast", ["現在の" + jp + "の数と下限を比較します。" + caveat[0], "Compare the active " + en + " count with an inclusive threshold." + caveat[1]],
      {unit, minimumStacks: ["必要な数の下限。未付与時の数は 0 です。", "Minimum required count. An absent buff counts as 0."]},
      ["バフを管理でき、現在値が下限以上なら `true`。それ以外は `false`。", "True if a buff manager is available and the count meets the threshold. Otherwise `false`."]);
  }
  const poison = forType("Poison_Buff");
  poison("BeforeRollDice", ["戦闘ダイスを振る前に、毒の数だけ最小値を下げる補正を付けます。", "Before rolling a combat die, reduce its minimum by the current Poison count."], {behavior: ["補正を受ける攻撃・守備ダイス。", "The attack or defense die receiving the modifier."]});
  poison("OnRollDice", ["毒の数に等しいダメージを所有者に与え、毒を半分にします。端数は切り捨て、0 で解除します。", "Deal buff damage equal to the Poison count to its owner, then halve the count, round down and remove it at zero."], {
    behavior: ["処理を発生させたダイス。出目はダメージ計算に使いません。", "The die triggering the effect. Its roll does not change the damage."]
  });

  keyword("IsBannedPage", ["追記ページも含めて、現在のページに禁書の制限があるか調べます。", "Check this page’s Banned restriction, including an inscribed page’s definition."], {page},
    ["禁書なら `true`。ページや定義がなければ `false`。", "True for a Banned page. False for a missing page or definition."]);
  keyword("IsEvolutionPage", ["ページの現在の面に進化条件が定義されているか調べます。", "Check the current face for an Evolution definition."], {page},
    ["定義があれば `true`。ページや進化設定がなければ `false`。", "True if configured. False for a missing page or Evolution definition."]);
  keyword("IsEvolvedPage", ["この 1 枚が今回の接待で進化によって手札に届いたか調べます。進化先と同じ ID だけでは判定されません。", "Check whether this copy reached the hand through Evolution in this reception. Sharing a target ID alone does not qualify."], {page},
    ["進化済みとして記録された実体なら `true`。未記録、`null`、接待外なら `false`。", "True for a recorded evolved copy. False if missing, unrecorded or outside a reception."]);
  keyword("AdvanceEvolutionInHand", ["通常手札の 1 枚を使用せずに、現在の面の進化を 1 回分進めます。必要回数に達すると元のページを除去し、次の幕のドロー時に進化先を渡します。", "Advance the current face by one use without playing it. Reaching the requirement removes the original and queues the evolved page for the next Scene’s draw phase."], {
    owner: ["通常手札にこのページを持つ、生存中のユニット。", "A living unit holding this copy in its ordinary hand."], page
  }, ["進捗が増えた場合も進化が確定した場合も `true`。手札外、進化設定なし、進化先が無効などの場合は `false`。", "True on either progress or completed Evolution. False if the copy is outside the hand, has no Evolution or cannot resolve its required target."]);
  const countArgs = {
    unit: ["`Self` で数えるユニット。`All` では参照しません。", "The unit counted for `Self`. Ignored for All."],
    period: ["`Scene` で現在の幕、`Wave` で現在の舞台、`Reception` で今回の接待を集計します。", "Use `Scene` for this `Scene`, `Wave` for this Act or `Reception` for the entire reception."],
    scope: ["`Self` で本人のみ、`All` で両陣営の全員。既定は `Self` です。", "`Self` counts only this unit. All counts everyone on both sides. Defaults to `Self`."]
  };
  const countReturn = ["条件に合う回数。記録がない場合や `Self` でユニットが `null` なら 0。", "The matching count, or 0 with no record or a `null` unit for `Self`."];
  keyword("GetEvolutionCount", ["進化が確定した回数を集計します。進化に至る前の使用回数は含みません。", "Count completed Evolutions. Partial progress toward Evolution is excluded."], countArgs, countReturn);
  keyword("GetIncinerationCount", ["焼却でページを破棄した回数を集計します。通常の破棄や焼却予約は含みません。", "Count committed Incinerations. Ordinary discards and pending burns are excluded."], countArgs, countReturn);
  keyword("IsIncinerationPage", ["現在の面に焼却の定義があるか調べます。光や手札の状態は問いません。", "Check the current face for Incineration regardless of Light or hand state."], {page},
    ["焼却が定義されていれば `true`。ページや設定がなければ `false`。", "True if Incineration is configured. False for a missing page or definition."]);
  const canBurn = ["司書のページ選択中で、本人が生存し、焼却可能な手札に対象があり、未予約の光が足り、他の焼却処理がなければ `true`。", "True during librarian page selection if the living librarian has the page in an eligible hand, can pay with unreserved Light and no burn is in progress."];
  keyword("CanIncinerate(BattleDiceCardModel)", ["今この 1 枚を焼却できるか調べます。所有者が未設定の場合も実際に持っている司書を探します。", "Check whether this page can be incinerated now. If its owner is unset, search for the librarian actually holding it."], {page}, canBurn);
  keyword("CanIncinerate(BattleUnitModel,BattleDiceCardModel)", ["表示中の手札にかかわらず、指定した司書がこの 1 枚を今焼却できるか調べます。", "Check whether this librarian can incinerate the specified copy now, regardless of which hand is visible."], {
    owner: ["手札と使用可能な光を確認する司書。", "The librarian whose hand and available Light to check."], page
  }, canBurn);

  const recollection = forType("Recollection_Runtime");
  const ability = forType("Recollection_Ability");
  const buff = forType("Recollection_Buff");
  const waiting = ["追憶を管理するユニット。", "The unit whose Reminiscence list to use."];
  const waitingPage = ["待機中のページの実体。`null` は指定できません。", "A waiting page instance. Supply a non-`null` reference."];
  const getWait = ["追憶の待機リストを管理する有効なバフを取得します。", "Find the active buff that manages the Reminiscence waiting list."];
  const waitResult = ["有効な `Recollection_Buff`。なければ `null`。", "The active `Recollection_Buff`, or `null` if absent."];
  keyword("GetReminiscence", getWait, {owner: waiting}, waitResult);
  recollection("Get", getWait, {unit: waiting}, waitResult);
  const registerWait = ["ページを追憶に入れます。同じ 1 枚がすでに待機中なら残り幕数を上書きします。別のユニットのページは無視します。", "Put a page into Reminiscence. Registering the same copy again replaces its countdown. A page owned by another unit is ignored."];
  const wait = ["戻るまでの幕数。1 未満は 1 になります。パッシブによる補正は自動適用されません。", "Scenes until return, with a minimum of one. Passive adjustments are not applied automatically."];
  keyword("ReturnCard", registerWait, {owner: waiting, card: page, turn: wait});
  recollection("Wait", registerWait, {unit: waiting, page, wait});
  const adjust = ["追憶で待機中の 1 枚の残り幕数を変更します。未登録なら何もしません。", "Adjust the remaining time for one page waiting in Reminiscence. Does nothing if the page is absent."];
  const change = ["加減する幕数。負数で短縮できますが、残りは最低 1 幕です。", "Signed change in Scenes. Negative values shorten the wait, down to one Scene."];
  keyword("AddTurnReturnCard", adjust, {owner: waiting, card: waitingPage, turn: change});
  buff("AdjustWait", adjust, {page: waitingPage, change});
  const remove = ["山札、使用中、予約中、捨て札から同じページの実体を取り除きます。手札は変更しません。", "Remove this copy from the draw, in-use, reserved and discard piles. The hand stays unchanged."];
  const piles = ["取り除く対象の山札などを管理する `BattleAllyCardDetail`。", "The `BattleAllyCardDetail` managing the source piles."];
  keyword("RemoveFromSourcePiles", remove, {detail: piles, card: page});
  recollection("RemoveFromSourcePiles", remove, {cards: piles, page});
  const waitingCount = ["待機中の実体の枚数。該当なしなら 0。", "`Number` of waiting copies, or 0 if none."];
  keyword("ReturnCardCount", ["追憶で待機中の枚数を取得します。`GetRecollectionCount` と同じ集計です。", "Count pages waiting in Reminiscence. This is an alias for `GetRecollectionCount`."], {owner: waiting}, waitingCount);
  keyword("GetRecollectionCount", ["追憶で待機中のページを 1 枚ずつ数えます。", "Count distinct page instances waiting in Reminiscence."], {unit: waiting}, waitingCount);
  keyword("IsRecollecting", ["現在、追憶で待機しているページがあるか調べます。", "Check whether the unit has any pages waiting in Reminiscence."], {unit: waiting},
    ["1 枚以上待機中なら `true`。なければ `false`。", "True if at least one page is waiting. Otherwise `false`."]);
  keyword("TryGetRecollectionRemaining", ["指定した 1 枚が追憶から戻るまでの残り幕数を調べます。", "Read the remaining Scenes before this copy returns from Reminiscence."], {
    unit: waiting, page, scenes: ["戻るまでの残り幕数。失敗時は 0。", "Remaining Scenes, or 0 on failure."]
  }, ["この実体が待機中なら `true`。ページが `null` または待機していなければ `false`。", "True for this waiting copy. False for a `null` page or one that is not waiting."]);
  keyword("GetRecollectionPages", ["追憶で待機中のページ一覧を取得します。後から待機や復帰が発生しても一覧の内容は変わりません。", "Take a snapshot of the pages waiting in Reminiscence. Later additions and returns do not change the list."], {unit: waiting},
    ["ページの実体を含む読み取り専用リスト。待機がなければ空です。", "A read-only list of the page instances, empty if none are waiting."]);
  ability("UnconfiguredWait", ["ページに正の追憶待機時間が設定されていない場合の既定値を、派生クラスで指定できます。", "Override the fallback wait when the page has no positive Reminiscence duration."], {page},
    ["待機させる幕数。既定は 0 で、0 以下なら待機しません。", "`Number` of Scenes to wait. Defaults to 0. Nonpositive values skip Reminiscence."]);
  ability("StartRecollection", ["ページの設定または `UnconfiguredWait` が正なら、有効なパッシブの補正を合計して追憶を開始します。", "Start Reminiscence when the page setting or `UnconfiguredWait` is positive. Active passive modifiers are added to the duration."],
    {unit: ["使用者。追憶の待機先となります。", "The user of the page whose waiting list receives it."], page});
  ability("OnUseCard", ["通常使用で追憶を開始します。保持用ページは除外します。条件付きの派生クラスでは待機させるときだけ base.OnUseCard()を呼びます。", "Start Reminiscence on normal use, excluding kept pages. In a conditional override, call base.OnUseCard() only when the page should wait."], {});
  ability("OnUseInstance", ["即時使用ページを使ったとき、使用した実体を追憶に入れる処理を開始します。", "Start Reminiscence for an On Play page used immediately."], {
    unit: ["ページの使用者。", "The user of the page."], self: ["即時使用したページの実体。", "The exact page instance used."],
    targetUnit: ["使用時の対象。既定の待機処理では使用しません。", "The selected target, unused by the default waiting logic."]
  });
  forType("Recollection_IWaitModifier")("AdditionalRecollectionWait", ["有効なパッシブに実装し、追憶開始時の待機幕数を調整します。複数の補正は合算されます。", "Implement on an active passive to adjust the starting Reminiscence duration. Multiple modifiers are summed."], {page},
    ["追加する幕数。負数なら短縮し、補正後は最低 1 幕です。", "Signed number of Scenes to add. Negative values shorten the wait, with a final minimum of one Scene."]);
  buff("OnRoundStart", ["`ExtraHand` が無効な場合に待機を 1 幕進めます。有効なら追憶手札の `OnRoundStart` が進めます。", "Advance the countdown one Scene when `ExtraHand` is disabled. With `ExtraHand` enabled, the Reminiscence hand handles this step."], {});
  buff("RemoveCard", ["この 1 枚を待機一覧と追憶手札から除きます。通常手札への復帰は行いません。最後の 1 枚ならバフを解除します。", "Remove this copy from the waiting list and Reminiscence hand without returning it to the ordinary hand. Removing the last copy clears the buff."],
    {page: waitingPage}, ["待機中の 1 枚を取り除けば `true`。未登録なら `false`。", "True if the page was removed. False if it was absent."]);
  buff("ReturnAllToDeck", ["すべての待機を解除し、ページを山札に戻してシャッフルします。", "End all waits, return the pages to the draw pile and shuffle it."], {});
  buff("AdvanceWaitingPages", ["各ページの残り幕数を 1 減らし、期限の来たページを手札へ戻します。`ExtraHand` が有効なら元の追加手札、既定の追加手札、通常手札の順で復帰先を探します。", "Advance each wait by one Scene and return due pages. With `ExtraHand` enabled, the original extra hand takes priority, then the default extra hand, then the ordinary hand."], {});

  const def = forType("Page_Keywords");
  const pageId = ["設定を調べるページの `LorId`。", "The `LorId` of the page definition to inspect."];
  const idArgs = {page: pageId};
  def("SetGeneratedPageKeywords", ["動的に生成したページの追憶と択一を登録・置換します。生成した定義が優先されます。ページを削除するときは wait に 0、nextFace に `null` を指定して登録を解除します。", "Register or replace Reminiscence and Choice on a generated page. The generated definition takes precedence. Pass 0 and `null` to remove the entry when retiring the page."], {
    page: ["生成したページの `LorId`。`null` と負の ID は例外になります。", "The generated page’s `LorId`. A `null` or negative ID throws."],
    wait: ["追憶の待機幕数。0 で追憶なし。負数は例外になります。", "Reminiscence duration in Scenes. Zero disables it. A negative value throws."],
    nextFace: ["択一の切り替え先。なしなら `null`。同一ページや負の ID は例外になります。", "Choice destination, or `null` to omit Choice. A self-reference or negative ID throws."]
  });
  def("IsBanned", ["ページ ID に対応する定義で禁書が指定されているか調べます。", "Check for Banned in the definition for a page ID."], idArgs,
    ["禁書なら `true`。未設定や `null` なら `false`。", "True for Banned. False for an unset flag or `null` ID."]);
  def("TryGetEvolution", ["ページの進化に必要な使用回数と進化先を取得します。", "Read the required uses and destination for Evolution."], {
    page: pageId, uses: ["進化に必要な総使用回数。未設定なら 0。", "Total uses required, or 0 if unset."],
    target: ["進化先の `LorId`。未設定なら `null`。", "The evolved page’s `LorId`, or `null` if unset."]
  }, ["進化定義があれば `true`。なければ `false`。", "True if Evolution is configured. Otherwise `false`."]);
  def("HasIncineration", ["ページ定義に焼却が登録されているか調べます。", "Check the page definition for Incineration."], idArgs,
    ["焼却があればコスト 0 でも `true`。なければ `false`。", "True if configured, including a zero cost. Otherwise `false`."]);
  def("GetGroupCombatCount", ["対群によって追加できる対象の数を取得します。", "Read the number of additional Group Combat targets."], idArgs,
    ["追加対象数。対群が未設定なら 0。", "The additional target count, or 0 if unset."]);
  def("TryGetBasePower", ["ページ XML の `BasePower` を調べます。`ExtraDice` を無効にしていても定義を参照できます。", "Read `BasePower` from the page XML, even when `ExtraDice` is disabled."], {
    page: pageId, value: ["定義された符号付きの基礎値。失敗時は 0。", "The signed base power, or 0 on failure."]
  }, ["0 を含む設定値があれば `true`。未設定なら `false`。", "True for a defined value, including zero. False if unset."]);
  def("TryGetIncinerationCost", ["焼却時に必要な光を定義から取得します。", "Read the Light required for Incineration from the page definition."], {
    page: pageId, cost: ["必要な光の量。未登録の場合も 0。", "Required Light, also 0 when unregistered."]
  }, ["焼却が登録されていれば無料でも `true`。未登録なら `false`。", "True for a configured Incineration, even if free. False if absent."]);
  def("MarkRecollectionChildren", ["子能力が追憶を処理する場合、親能力に印を付けて追憶が二重に始まるのを防ぎます。", "When a child handles Reminiscence, mark its wrapper as responsible so the automatic handler does not run twice."], {
    wrapper: ["子能力を呼ぶ親のページ能力。`null` なら無視します。", "The parent ability invoking the child scripts. Null is ignored."],
    children: ["追憶の処理を調べる子能力の配列。`null` なら何もしません。", "The child abilities to check. A `null` array is ignored."]
  });
  def("TryGetRecollectionWait", ["ページに設定された追憶の待機幕数を取得します。待機開始後の残り幕数は `TryGetRecollectionRemaining` で調べます。", "Read the configured Reminiscence duration. Use `TryGetRecollectionRemaining` for a copy already waiting."], {
    source: pageId, wait: ["設定された待機幕数。未設定なら 0。", "Configured duration in Scenes, or 0 if absent."]
  }, ["正の待機幕数があれば `true`。それ以外は `false`。", "True for a positive duration. Otherwise `false`."]);
  def("TryGetChoiceTarget", ["現在のページ定義から択一の切り替え先を取得します。", "Read the Choice destination from the current page definition."], {
    source: pageId, target: ["切り替え先の `LorId`。登録がなければ `null`。", "Destination `LorId`, or `null` when unregistered."]
  }, ["切り替え先があれば `true`。なければ `false`。", "True if a destination exists. Otherwise `false`."]);
  def("TryRegisterChoiceTarget", ["既存のページに択一の移動先を一方向だけ登録します。XML などで設定済みの移動先は上書きしません。", "Register a one-way Choice destination on an existing page. A destination already set by XML or earlier code is preserved."], {
    source: ["切り替え元の `LorId`。", "Source page `LorId`."], target: ["切り替え先となる別ページの `LorId`。", "`LorId` of a different destination page."]
  }, ["登録できれば `true`。`null`、負の ID、同一ページ、登録済みの場合は `false`。", "True if registered. False for `null`, negative or matching IDs or an existing destination."]);
})();
