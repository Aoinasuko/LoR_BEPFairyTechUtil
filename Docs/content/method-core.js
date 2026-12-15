// Descriptions are paired as [Japanese, English]. The signature index supplies types and defaults.
(() => {
  'use strict';
  const add = window.BEPMethod;
  const features = 'BEPFTU.Base.Features';
  const id = ['`Feature.Id` の値。`ExtraDice` のように大文字と小文字を区別して指定します。','Case-sensitive `Feature.Id`, for example `ExtraDice`.'];
  add('BEPFTU.Base.Bootstrap', 'OnInitMod', [
    'Device Of Hermes が呼ぶ初期化処理です。機能一覧と保存済みの選択を読み、ページ保護を適用してから対象の DLL を依存関係に沿って登録します。`Base` が有効なときは処理を終了します。',
    'Device Of Hermes invokes this initializer. It reads the feature list and saved selection, installs page protection and registers selected DLLs in dependency order. It exits early if `Base` is already active.'
  ], {});
  add(features,'IsActive',['今回の起動で機能が登録されたかを調べます。読み込みに失敗した機能は選択済みでも対象外です。','Checks whether a feature was registered in this session. A selected feature that failed to load is inactive.'],
    {id},['登録済みなら `true`。未登録または不明な ID なら `false`。','`true` for an active feature, `false` for an inactive or unknown ID.']);
  add(features,'IsEnabled',['次回起動用の設定で機能が選択されているかを確認します。','Checks the feature selection saved for the next launch.'],
    {id},['選択されていれば `true`。未選択または不明な ID なら `false`。','`true` if selected, or `false` for an unselected or unknown ID.']);
  add(features,'SetEnabled',[
    '次回の起動に向けて機能の選択を保存します。必須・非表示の機能や設定済みの値は変更しません。未登録の ID を指定するか、必須機能に必要な依存関係を解除すると例外が発生します。',
    'Saves a feature selection for the next launch. Required and hidden features and unchanged settings are skipped. Unknown IDs and attempts to remove a mandatory dependency raise an exception.'
  ],{id,enabled:['`true` で必要な機能も有効化します。`false` でこの機能に依存する機能も解除します。','`true` enables prerequisites too. `false` also deselects features that depend on this one.']});
  const paths = 'BEPFTU.Base.ModPaths';
  const feature = ['保存先のフォルダ名を 1 つ指定します。空白だけの名前、`.`、`..`、パス区切り文字を含む名前は使えません。','One folder name. Blank names, `.`, `..` and names containing path separators are invalid.'];
  add(paths,'SaveFolder',['ゲームのセーブ先にある `B.E.P Fairy Tech Util` 配下のフォルダを取得し、未作成なら作ります。','Opens or creates a feature folder under `B.E.P Fairy Tech Util` in the game save directory.'],
    {feature},['保存先フォルダの絶対パス。','Absolute path of the save folder.']);
  add(paths,'LegacyCopy',['旧データを機能の保存先にコピーします。元ファイルがない場合、またはコピー先がすでにある場合は何もしません。元ファイルは残ります。','Copies existing legacy data into the feature folder, leaving the original intact. Skips missing sources and existing destinations.'],
    {sourceFile:['旧ファイルのパス。','Path to the existing file.'],feature,destinationFileName:['移行先のファイル名。フォルダ名や区切り文字は含めません。','Destination filename without directories or separators.']});
  const protection = 'BEPFTU.Base.PageProtection';
  add(protection,'IsBlank',['バトルページの定義が、欠けたデータを保護するための「空白のページ」かを確認します。','Checks whether the Combat Page is a blank placeholder protecting missing data.'],
    {card:['判定するページ定義。ID と登録されたインスタンスの両方を確認します。','Combat Page definition. Both the ID and registered instance must match.']},
    ['保護用の定義なら `true`。通常の定義や `null` は `false`。','`true` for a registered placeholder. Ordinary definitions and `null` return `false`.']);
  add(protection,'IsBroken',['コアページの定義が保護用の代替ページかを確認します。','Checks whether a Key Page definition is a recovery placeholder.'],
    {book:['調べるコアページの定義。`BookModel` からは `ClassInfo` を渡します。','Key Page definition, typically `BookModel.ClassInfo`.']},
    ['保護用に登録された定義なら `true`。それ以外や `null` は `false`。','`true` for a registered broken page, otherwise `false`, including for `null`.']);
  add(protection,'BrokenBook',['復元に必要な ID を保持する、装着できない代替コアページを作ります。','Creates an unequippable Key Page placeholder that preserves the original ID for recovery.'],
    {id:['元のページのパッケージ ID と数値 ID を含む `LorId`。','Non-null `LorId` with the original package and numeric ID.'],
     fusion:['`true` で「壊れた合成ページ」、`false` で「壊れたページ」と表示します。','`true` labels it Broken Fused Page, `false` labels it Broken Page.']},
    ['`IsBroken` が `true` を返す新しい `BookXmlInfo`。','A new `BookXmlInfo` recognized by `IsBroken`.']);

  const symbols='BEPFTU.CustomBattleSymbol.BattleSymbols';
  const symId=['提供 MOD のパッケージ ID と `Symbols.xml` の正の数値 ID を組み合わせた `LorId`。','The provider’s package ID and positive numeric ID from `Symbols.xml`, combined in a `LorId`.'];
  const librarian=['戦闘表象の所持情報を参照する司書。','Librarian whose Battle Symbol inventory is used.'];
  const fighter=['戦闘中の司書。対応する司書データの所持情報を参照します。','Librarian in battle. The check uses the underlying librarian inventory.'];
  const victory=['`true` なら接待に勝利した場合のみ付与します。既定の `false` なら通常の敗北時も付与対象です。','`true` requires a win. The default `false` also allows an ordinary defeat.'];
  const queued=['新規に予約した場合、または勝利限定の予約を無条件に変更した場合は `true`。取得済み、重複、対象外の場合は `false`。','`true` for a new request or for relaxing a win-only requirement. Returns `false` for owned symbols, redundant requests or ineligible recipients.'];
  const equipped=['`true` なら装着中のものだけ、`false` なら未装着の所持品も含めます。','`true` considers equipped symbols only. `false` includes unequipped ones.'];
  const has=['条件に合う表象があれば `true`。未登録や該当なしの場合は `false`。','`true` for a matching symbol, `false` if the ID is unregistered or no match is found.'];
  add('BEPFTU.CustomBattleSymbol.BattleSymbolGrantScript','TryQueueReward',
    ['獲得条件スクリプト自身の表象を、所有者の接待リザルト報酬として予約します。','Queues this grant script’s Battle Symbol for its owner on the reception results screen.'],{requireVictory:victory},queued);
  add(symbols,'IsRegistered',['カスタム戦闘表象の定義を検索します。','Looks up a custom Battle Symbol definition.'],{id:symId},
    ['定義が登録済みなら `true`、見つからなければ `false`。','`true` if a definition is registered, otherwise `false`.']);
  add(symbols,'TryGrant',['司書に戦闘表象を未装着で付与します。変更は次の通常セーブで保存されます。','Grants a Battle Symbol unequipped. The next normal library save persists the change.'],
    {unit:librarian,id:symId},['新たに取得できれば `true`。取得済み、未登録、保存データの読み取り不可などの場合は `false`。','`true` on a new grant. Returns `false` for duplicates, missing definitions or unreadable inventory data.']);
  for(const [type,unit] of [
    ['BattleUnitModel',['プレイヤー陣営の戦闘ユニット。敵は対象外です。','Player-side combat unit. Enemy units are rejected.']],
    ['UnitBattleDataModel',['接待に参加する司書の戦闘データ。舞台をまたいでも、司書が死亡しても同じデータを参照できます。','Participating librarian’s battle data, retained across Acts and after death.']]
  ]) {
    add(symbols,'TryQueueReward('+type+',LorId,bool)',
      ['参加中の司書に、接待リザルトで渡す表象を予約します。ページ探索、模擬戦、途中離脱は付与対象外です。','Queues a Battle Symbol for a participating librarian at reception results. Exploration, sparring and abandoned receptions do not grant the reward.'],
      {unit,id:symId,requireVictory:victory},queued);
  }
  add(symbols,'TryEquip',['所持している未装着の戦闘表象を探し、装着を試みます。','Finds the owned, unequipped Battle Symbol and tries to equip it.'],{unit:librarian,id:symId},
    ['装着に成功すると `true`。未所持、装着済み、データを読み取れない場合などは `false`。','`true` on success, `false` if unavailable, already equipped or inventory data cannot be read.']);
  add(symbols,'TryUnequip',['指定した戦闘表象の装着を解除します。所持状態は維持します。','Unequips the specified Battle Symbol while retaining ownership.'],{unit:librarian,id:symId},
    ['解除できれば `true`。未装着、未登録、データを読み取れない場合などは `false`。','`true` on success, `false` if unequipped, unregistered or inventory data cannot be read.']);
  for(const [type,unit] of [['UnitDataModel',librarian],['BattleUnitModel',fighter]]) {
    add(symbols,'HasSymbol('+type+',LorId,bool)',['指定した司書が戦闘表象を所持または装着しているか調べます。','Checks whether the specified librarian owns or wears the Battle Symbol.'],{unit,id:symId,equippedOnly:equipped},has);
  }
  add(symbols,'AnyInLibrary',['開放済みの階にいる全司書から、条件を満たす司書を探します。','Searches librarians on all unlocked floors for at least one match.'],{id:symId,equippedOnly:equipped},has);
  add(symbols,'AnyInTeam',['現在の戦闘で指定陣営に登録されたユニットの中から、条件を満たすユニットを探します。','Searches the units registered to one faction in the current battle.'],
    {faction:['対象となる陣営。','Faction to search.'],id:symId,equippedOnly:equipped},has);

  const routes='BEPFTU.CustomReceptionLine.ReceptionRoutes';
  const panel=['現在の招待状パネル。`ActiveControl` が利用できる状態で渡します。','Current invitation panel with an initialized `ActiveControl`.'];
  const stage=['対象にする接待の定義。`AvailableStages` で取得できます。','Reception definition, such as an item returned by `AvailableStages`.'];
  add(routes,'AvailableStages',['招待状パネルで有効かつ入口が表示されている、解放済みのカスタムストーリーラインを調べます。','Examines unlocked custom storylines with active, visible entry points on the invitation panel.'],
    {panel},['各ルートでプレイ可能な接待の列。該当しなければ空になります。','Sequence of playable stages across those routes, empty if none qualify.']);
  add(routes,'CanSelect',['現在のルートで接待が解放されているかを、画面の選択を変えずに確認します。','Checks playability on the available routes without changing the UI selection.'],
    {panel,stage},['選択候補にできるルートがあれば `true`。未解放や `null` の場合は `false`。','`true` when a route offers this stage, `false` for locked or null stages.']);
  add(routes,'Select',['接待に対応するルートを表示し、その接待を選択します。招待状の送信は行いません。','Opens a matching route and selects the stage. The invitation remains unsent.'],
    {panel,stage},['選択が完了すれば `true`。別のルートを表示中など、切り替えできない場合は `false`。','`true` when selected, or `false` if the UI cannot switch, for example while another route is open.']);
})();
