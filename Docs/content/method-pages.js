(() => {
  'use strict';
  const add=window.BEPMethod;
  const api='BEPPageAppend.PageInscriptionApi';
  const owner=['呼び出し元 MOD のパッケージ ID。空文字や空白は使えません。作成から解放まで同じ値を使います。','Package ID of the calling mod. Use the same nonblank value for creation and release.'];
  add(api,'GetCreatedPages',['プレイヤーが追記したページのうち、素材を解決でき、一覧に表示できるものを取得します。装着中のページも含みます。','Lists visible player inscriptions whose ingredients are available, including equipped copies.'],{},
    ['参照用のページ定義一覧。定義は変更せず、戦闘用の複製には `CopyTemporary` を使います。','List of page definitions. Treat the definitions as read-only and use `CopyTemporary` for battle copies.']);
  add(api,'GetKeyPageFusionId',['所持しているコアページの現在の合成を識別します。','Identifies the current fusion on an inventory Key Page.'],
    {book:['対象のコアページのインスタンス。同じ定義の別の本とは区別されます。','Specific Key Page instance. Copies with the same definition can have different fusions.']},
    ['再読み込み後も同じ合成を示す ID。通常のコアページなら `null`。','Fusion ID that persists across reloads, or `null` for an ordinary Key Page.']);
  add(api,'GetReservedKeyPageMaterials',['有効な合成レシピに素材として確保されている本を集めます。','Collects the books held as materials by active fusion recipes.'],{},
    ['確保された `BookModel` の配列。参照専用として扱い、他の司書に装着させないでください。','Array of reserved `BookModel` instances. Treat them as read-only and unavailable for equipment.']);
  add(api,'GetDeploymentLibrarians',['接待の装備制限を判定するときに対象となる出撃司書を取得します。','Identifies the librarians checked against reception equipment restrictions.'],
    {controller:['現在の舞台と階の情報を持つコントローラー。','Controller for the current stage and floor.']},
    ['選択された生存司書の列。未選択なら最初の生存者を返し、階の情報がなければ空になります。','Selected living librarians, falling back to the first survivor when none are selected. Empty when the floor is unavailable.']);
  add(api,'IsInscribed',['パッケージ ID が追記ページ用か調べます。旧形式、戦闘用の一時ページ、敵用レシピも対象です。','Checks for an inscription package, including legacy, temporary and enemy recipe packages.'],
    {id:['判定するバトルページの `LorId`。','Combat Page ID to inspect.']},
    ['対象のパッケージなら `true`。個別ページの存在は確認しません。`null` は `false`。','`true` for an inscription package. The individual page is not looked up. A null ID returns `false`.']);
  add(api,'CreateTemporary',[
    '通常のバトルページ 2 枚から戦闘用の追記ページを作り、専用 ID で一時登録します。両方のダイス番号を `-1` にすると元ページのダイスを保ちます。素材やダイス番号が不正な場合は例外が発生します。',
    'Builds a temporary inscription from two ordinary Combat Pages and registers it for battle. Leave both die indices at `-1` to keep the original dice. Invalid source pages or die selections raise an exception.'
  ],{owner,
    basis:['追記元の通常ページ。コストやダイス構成の基準になります。','Ordinary base page that determines the cost and initial dice.'],
    material:['効果を提供する通常ページ。コストは追記元以下にします。','Ordinary donor page costing no more than the base.'],
    baseDie:['追記元の対象ダイスの 0 始まりの位置。変更時は `materialDie` も指定します。','Zero-based die position on the base page. Select a material die as well when changing it.'],
    materialDie:['素材から使うダイスの 0 始まりの位置。','Zero-based position of the donor die on the material page.'],
    effectOnly:['`true` なら元のダイスに素材の能力を追加します。両方の位置と素材側の能力が必要です。`false` で位置を指定するとダイスごと置き換えます。','`true` adds only the donor ability and requires both indices and a scripted donor die. `false` replaces the selected die when indices are supplied.']},
    ['所持品に入らない一時ページ。使い終わったら `ReleaseTemporary` または `ClearTemporary` で解放します。','A temporary page excluded from inventory. Release it with `ReleaseTemporary` or `ClearTemporary` after use.']);
  add(api,'CopyTemporary',['名前・画像・効果を引き継いだ追記ページの複製を、別の ID で戦闘用に登録します。','Registers an independent battle copy of an inscription under a new ID, preserving its name, artwork and effects.'],
    {owner,source:['登録中のプレイヤー追記ページ。`GetCreatedPages` で取得した定義を渡します。未登録なら例外になります。','Active player inscription from `GetCreatedPages`. An unregistered definition raises an exception.']},
    ['戦闘後に解放する一時ページの定義。','The temporary definition to release after battle.']);
  add(api,'ReleaseTemporary',['戦闘や舞台で使用し終わった一時ページを選んで登録解除します。他の MOD が所有するページには影響しません。','Unregisters selected temporary pages once the Act or battle no longer needs them. Pages owned by other mods are unaffected.'],
    {owner,pages:['作成時に受け取った一時ページのインスタンス列。ID が同じ別の定義や `null` は無視します。','Original temporary instances returned at creation. Null entries and different objects with matching IDs are ignored.']});
  add(api,'ClearTemporary',['指定した所有者が作成した一時ページをすべて登録解除します。戦闘で参照されなくなった後に呼び出します。','Unregisters all remaining temporary pages for one owner. Call after combat has stopped using them.'],{owner});

  const sim='BEPFTU.SimulationBattle.';
  add(sim+'SimulationHandActions','Register',['模擬戦の相手が手札から実行できる操作を登録します。同じ ID を再登録すると処理を置き換えます。ID が空白、またはコールバックが `null` の場合は例外になります。','Registers a hand action for sparring opponents. Reusing an ID replaces its callbacks. A blank ID or null callback raises an exception.'],
    {id:['MOD 固有の接頭辞を付けた操作 ID。大文字と小文字は区別されます。','Case-sensitive action ID with a mod-specific prefix.'],
     preview:['手札状態と 0 始まりの位置から効果を予測する関数。戦闘状態は変更せず、実行不可なら `null` を返します。','Predicts a `HandActionEffect` from a hand snapshot and zero-based slot. Leave battle state unchanged and return `null` if unavailable.'],
     execute:['採用時に所有者と対象ページの実体を受け取り、操作に成功したら `true` を返す関数。','Receives the owner and the chosen physical page when the action is selected. Return `true` on success.']});
  add(sim+'WorkerPlayer','Boot',['模擬戦の手札評価を行う専用プロセスの起動処理です。必要なセッション情報がなければアプリを終了するため、通常のゲーム内から呼び出さないでください。','Starts the dedicated process for sparring hand trials. Missing session data causes the application to quit. Leave this entry point to the worker process.'],{});

  function menu(type, condition, buttons) {
    add(type,'IsAvailable',['現在の画面でメニューを開けるか調べます。','Checks whether the current UI permits this menu.'],{},condition);
    for(const [name,ja,en] of buttons) add(type,name,[
      '`IsAvailable()` が `true` の場合に'+ja+'を開きます。条件を満たさなければ何もしません。',
      'Opens '+en+' when `IsAvailable()` returns `true`. Otherwise it leaves the UI unchanged.'
    ],{});
  }
  menu('BEPSaveBattleFormation.ExMenuActions',
    ['初期化済みで、階層画面にいて戦闘構成メニューが閉じているときに `true` を返します。','`true` after initialization on the Library floor screen while the formation menu is closed.'],
    [['Open','戦闘構成保存メニュー','the battle formation menu']]);
  menu('BEPPageAppend.ExMenuActions',
    ['初期化後、ネズミの接待をクリアし、階層画面で追記・合成の両画面を閉じていると `true` を返します。','`true` after initialization and clearing the Rats, on the Library floor screen with the inscription and fusion windows closed.'],
    [['OpenInscription','ページ追記画面','the page inscription window'],['OpenCoreFusion','コアページ合成画面','the Key Page fusion window']]);
  menu('BEPRaidBattle.ExMenuActions',
    ['初期化済みで進行データを読み取れ、残響楽団の最初の接待が進行中でない階層画面で `true` を返します。','`true` when initialized with readable raid progress on the Library floor screen, outside the initial Reverberation Ensemble battle.'],
    [['OpenRaids','レイドバトル一覧','the raid battle list']]);
  menu(sim+'MenuActions',
    ['初期化後、階層画面で残響楽団の最初の接待が進行中でなければ `true` を返します。','`true` after initialization on the Library floor screen outside the initial Reverberation Ensemble battle.'],
    [['Open','模擬戦の階選択画面','floor selection for sparring']]);
  add('BEPFTU.BattlePageDescSize.Entry','Open',['バトルページの説明文のサイズを変更する設定画面を開きます。','Opens the settings for Combat Page description text size.'],{});
  add('BEPFTU.DevAnimationEditer.AnimationEditorInitializer','Open',['ダイス攻撃アニメーションの編集画面を開きます。ポップアップを表示できないときや編集中は新しい画面を開きません。','Opens the dice attack animation editor unless a popup or editor is already open or the popup manager is unavailable.'],{});
  add('BEPFTU.Record.Gallery','Open',['録画一覧をポップアップで表示します。ポップアップ管理機能が使えないときや他の画面を表示中は何もしません。','Opens the recording gallery if the popup manager is available and no other popup is open.'],{});
})();
