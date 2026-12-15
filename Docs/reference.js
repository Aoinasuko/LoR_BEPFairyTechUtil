// Match bilingual descriptions to the existing signature index, including overloads.
(() => {
  'use strict';
  const moduleTitles = {
    Base: ["基礎機能", "Base"],
    ExtraMenu: ["拡張メニュー", "Extra menu"],
    ExtraManual: ["追加マニュアル", "Mod manuals"],
    ExtraHand: ["追加手札", "Extra hands"],
    BattleFormation: ["戦闘構成保存", "Battle formations"],
    UI: ["UI拡張", "Interface"],
    CustomReceptionLine: ["カスタム接待ストーリーライン", "Custom reception storylines"],
    ReceptionList: ["接待一覧", "Reception list"],
    ExtraDice: ["追加ダイス", "Additional dice"],
    ExtraKeyword: ["追加キーワード", "Additional keywords"],
    FixKeywordDesc: ["キーワード説明修正", "Keyword description fix"],
    SubTargetSelect: ["サブターゲット選択", "Sub-target selection"],
    PageAppend: ["ページ追記・合成", "Page inscription and fusion"],
    PageAppendReception: ["ページ合成連戦", "Inscribed receptions"],
    Raid: ["レイドバトル", "Raid battles"],
    Shop: ["ショップ", "Library shop"],
    SimulationBattle: ["模擬戦", "Floor Sparring"],
    PageExplorationBattle: ["ページ探索バトル", "Page Exploration Battle"],
    DevAnimationEditer: ["ダイス攻撃アニメーション編集", "Dice attack animation editor"],
    Record: ["戦闘録画", "Battle recording"],
    BattlePageDescSize: ["バトルページ説明サイズ", "Combat Page description size"],
    SwapLibrarian: ["司書補の入れ替え", "Swap assistant librarians"],
    FavoriteFolder: ["お気に入りフォルダ", "Favorite folders"],
    CustomBattleSymbol: ["カスタム戦闘表象", "Custom battle symbols"],
    RuinaDuelPatch: ["RuinaDuel 連携", "RuinaDuel compatibility"]
  };
  const guides = {
    Base:'api-base', ExtraMenu:'api-menu', ExtraManual:'xml-manual', ExtraHand:'api-hands',
    BattleFormation:'play-formations', UI:'play-ui', CustomReceptionLine:'api-routes',
    ReceptionList:'play-receptions', ExtraDice:'api-dice', ExtraKeyword:'api-keywords',
    FixKeywordDesc:'play-ui', SubTargetSelect:'play-targets', PageAppend:'api-pages',
    PageAppendReception:'play-chain', Raid:'play-raid', Shop:'api-accessories',
    SimulationBattle:'api-sparring', PageExplorationBattle:'play-exploration',
    DevAnimationEditer:'play-animation', Record:'play-record', BattlePageDescSize:'play-page-size',
    SwapLibrarian:'play-swap-librarian', FavoriteFolder:'play-favorite-folder',
    CustomBattleSymbol:'api-symbols', RuinaDuelPatch:'play-duel'
  };
  const html = value => String(value).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
  const rich = value => html(value).replace(/`([^`]+)`/g,'<code>$1</code>');
  const all = new Map(), byType = new Map();
  const compact = value => value.replace(/\s+/g, '');
  function parse(signature) {
    const match = signature.match(/^(?:(?:public|protected|static|override|virtual|abstract|sealed)\s+)*(\S+)\s+(\w+)\((.*)\)$/);
    if (!match || match[1]==='public' || match[1]==='protected') return null;
    const [,result,name,args] = match;
    // The declarations can contain generic delegates with comma-separated type arguments.
    const params=[];
    let depth=0, start=0;
    for(let i=0; i<args.length; i++) {
      if(args[i]==='<') depth++;
      if(args[i]==='>') depth--;
      if((args[i]===',' && !depth) || i===args.length-1){
        const raw=args.slice(start,i===args.length-1 ? i+1 : i).trim();
        const [head,initial] = raw.split(' = ');
        const boundary = head.lastIndexOf(' ');
        params.push({type:head.slice(0,boundary),name:head.slice(boundary+1),initial,raw});
        start=i+1;
      }
    }
    return {name,result,params,signature};
  }

  const modules = Object.entries(window.BEPAssemblies).map(([key,definitions])=>{
    const mod = {key, id:'dll/'+key, title:'BEPFTU.'+key+'.dll', feature:moduleTitles[key], guide:guides[key], methods:[], types:[]};
    for(const type of definitions){
      const short=type.name.split('.').pop();
      const methods=type.members.map(parse).filter(Boolean);
      byType.set(type.name,methods);
      if(methods.length) mod.types.push({name:type.name,short,methods});
      for(const m of methods) {
        const types=m.params.map(p=>p.type);
        const overloaded=methods.some(o=>o!==m && o.name===m.name);
        m.type=type.name;
        m.short=short;
        m.module=key;
        m.label=m.name+(overloaded?'('+types.join(', ')+')':'');
        m.id='api/'+key+'/'+short+'/'+m.name+(overloaded?'-'+types.join('-').replace(/[^\w.-]/g,''):'');
        m.title=m.name;
        mod.methods.push(m);
        const id=type.name+'.'+compact(m.label);
        if(all.has(id))throw new Error('Duplicate API '+id);
        all.set(id,m);
      }
    }
    return mod;
  });

  window.BEPMethod=(type,key,summary,params={},returns)=>{
    const id=type+'.'+compact(key);
    const m=all.get(id);
    if(!m || m.summary) throw new Error('Unknown or duplicate method '+id);
    Object.assign(m,{summary,descriptions:params,returns});
  };
  for(const mod of modules) {
    for(const m of mod.methods.filter(m=>m.name==='OnInitializeMod')){
      const [ja,en]=mod.feature;
      window.BEPMethod(m.type,m.name,[
        '「'+ja+'」の初期化処理です。機能が選択され、読み込み条件を満たすとローダーから呼び出されます。ほかの MOD から手動で呼び出す必要はありません。',
        'Initializes the '+en+' feature. The loader invokes this when the feature is selected and its loading requirements are met. Leave this call to the loader.'
      ]);
    }
  }

  function links(type,lang,full=false) {
    return byType.get(type).map(m=>'<a class="method-link" href="#'+m.id+'"><strong>'+html(full?m.signature:m.label)+'</strong><span>'+
      rich(m.summary?.[lang==='ja'?0:1]||'')+'</span></a>').join('');
  }
  window.BEPReference={modules,links,html,rich,isMethod:signature=>!!parse(signature)};
})();
