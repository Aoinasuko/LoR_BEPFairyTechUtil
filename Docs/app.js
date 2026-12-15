(() => {
  'use strict';
  const byId = id => document.getElementById(id);
  const repo = 'https://github.com/Aoinasuko/LoR_BEPFairyTechUtil';
  const language = new URL(location.href).searchParams.get('lang');
  let saved;
  try { saved = localStorage.getItem('bepftu-docs-language'); } catch (_) { /* file preview or restricted storage */ }
  const lang = [language, saved].find(value => value === 'en' || value === 'ja') ||
    (navigator.language.startsWith('ja') ? 'ja' : 'en');
  try { localStorage.setItem('bepftu-docs-language', lang); } catch (_) { /* URL still works */ }

  const text = lang === 'ja' ? {
    index: 'ドキュメント', search: '機能・操作・API を検索', empty: '一致する項目がありません。',
    nav: '目次', skip: '本文へ', home: 'はじめに', title: 'プレイ・MOD開発ガイド',
    intro: 'ゲーム内の操作と、MOD 開発に使える XML 設定・C# API を紹介します。',
    play: '機能説明', playIntro: '導入と初期設定、ページ探索バトルの始め方、合成やショップの使い方を紹介します。',
    xml: 'XML設定', api: 'C# API', xmlIntro: '自分のMODに独自の接待マップや追加手札、ショップの商品を追加する方法を説明します。',
    apiIntro: 'DLL ごとにメソッドの動作、引数、戻り値を確認できます。',
    editor: '戦闘表象の位置調整ツール', editorIntro: '正面と横向きのPNGを配置し、位置と大きさをXMLに書き出せます。',
    setup: 'ゲームを始める前に', order: '読み込み順', features: '機能の有効化', manual: 'ゲーム内の解説',
    orderText: 'MOD使用モードで、Device Of Hermes、B.E.P Fairy Tech Utilの順に有効にします。ほかのMODが提供する接待やページで遊ぶには、そのMODも続けて有効にしてください。',
    featuresText: '図書館の階層画面で N キーを押して拡張メニューを開きます。「使用機能設定」で使いたい機能を選び、ゲームを再起動します。',
    featureList: '機能名・IDから操作を調べる',
    manualText: '「追加マニュアル」が有効なら、F1でマニュアルを開き「B.E.P Mods」タブから各機能の説明を読めます。',
    sample: '自分のMODに接待マップを追加する', storyGuide: '入口の配置と接待の解放条件を設定する',
    sampleText: '配布版の Examples/CustomReceptionLine/StoryLines.xml は、複数の接待を順に解放する記述例です。このファイルだけでは接待は追加されません。自分のMODで使う場合は、接待と本のID、画像のパス、翻訳キーを自分のMODに合わせてください。',
    viewSample: '同梱のStoryLines.xmlをGitHubで見る', previous: '前の項目', next: '次の項目', pages: '項目の移動',
    missing: '項目が見つかりません', back: '目次の先頭に戻る',
    filter: 'DLL・型・メンバー名で絞り込み', noType: '該当する型がありません。'
  } : {
    index: 'Documentation', search: 'Search guides and APIs', empty: 'No matching topics.',
    nav: 'Contents', skip: 'Skip to content', home: 'Getting started', title: 'Player and modding guide',
    intro: 'Learn the in-game controls or build your own mod using XML settings and the C# API.',
    play: 'Gameplay features', playIntro: 'Set up the mod, start a Page Exploration Battle, combine pages and use the shop.',
    xml: 'XML configuration', api: 'C# API', xmlIntro: 'Add reception maps, extra hands and shop products to your mod.',
    apiIntro: 'Browse methods by DLL to see what they do, which arguments they take and what they return.',
    editor: 'Battle Symbol editor', editorIntro: 'Position and resize the front and side PNGs, then copy the XML into your mod.',
    setup: 'Before you play', order: 'Load order', features: 'Enable features', manual: 'In-game help',
    orderText: 'Start the game with mods enabled. Load Device Of Hermes first, then B.E.P Fairy Tech Util. To play with receptions or pages from other mods, load those mods after both.',
    featuresText: 'Press N on the Library floor screen. Open “Feature settings”, select the features you want and restart the game.',
    featureList: 'Find a guide by feature name or ID',
    manualText: 'With Mod manuals enabled, press F1 and select the “B.E.P Mods” tab to read the guides in the game.',
    sample: 'Add a reception map to your mod', storyGuide: 'Place an entry button and set unlock conditions',
    sampleText: 'The included Examples/CustomReceptionLine/StoryLines.xml shows how to unlock receptions in sequence. The file alone does not add any receptions. To adapt it, use the reception IDs, book IDs, image paths and localization keys from your own mod.',
    viewSample: 'View the included StoryLines.xml on GitHub', previous: 'Previous topic', next: 'Next topic', pages: 'Topic navigation',
    missing: 'Topic not found', back: 'Return to the guide',
    filter: 'Filter by DLL, type or member name', noType: 'No matching types.'
  };

const icons = {
  search:'<circle cx="10.5" cy="10.5" r="7.5"/><path d="m16 16 5 5"/>',
  book:'<path d="M12 6C9 4 5 3 2 4v15c3-1 7 0 10 2 3-2 7-3 10-2V4c-3-1-7 0-10 2v15"/>',
  cube:'<path d="m12 2 9 5v10l-9 5-9-5V7zM3 7l9 5 9-5m-9 5v10"/>',
  grid:'<rect x="3" y="3" width="7" height="7" rx="1.3"/><rect x="14" y="3" width="7" height="7" rx="1.3"/><rect x="3" y="14" width="7" height="7" rx="1.3"/><rect x="14" y="14" width="7" height="7" rx="1.3"/>',
  down:'<path d="m6 9 6 6 6-6"/>',
  right:'<path d="m9 6 6 6-6 6"/>',
  left:'<path d="m15 6-6 6 6 6"/>',
  close:'<path d="m6 6 12 12M6 18 18 6"/>',
  menu:'<path d="M3 6h18M3 12h18M3 18h18"/>',
  external:'<path d="M14 4h6v6M20 4 10 14M19 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5"/>',
  globe:'<circle cx="12" cy="12" r="9.5"/><ellipse cx="12" cy="12" rx="4.2" ry="9.5"/><path d="M2.5 12h19"/>',
  sun:'<circle cx="12" cy="12" r="4.5"/><path d="M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1.5 1.5m11 11L19 19M5 19l1.5-1.5m11-11L19 5"/>',
  moon:'<path d="M20.9 14A9.5 9.5 0 0 1 10 3.1 9.3 9.3 0 1 0 20.9 14Z"/>',
  check:'<path d="m4 12 5 5L20 6"/>',
  copy:'<rect x="8" y="8" width="13" height="13" rx="2.5"/><path d="M15 5V4a1.5 1.5 0 0 0-1.5-1.5H5A2.5 2.5 0 0 0 2.5 5v8.5A1.5 1.5 0 0 0 4 15h1"/>',
  chain:'<path d="m10 13 4-4m-4.3-.5 3.8-3.8a4.2 4.2 0 0 1 6 6l-3.8 3.8m-1.4 1-3.8 3.8a4.2 4.2 0 0 1-6-6l3.8-3.8"/>',
  list:'<path d="M8 5h13M8 12h13M8 19h13M3 5h.3M3 12h.3M3 19h.3"/>',
  fold:'<path d="m7 4 5 5 5-5M7 20l5-5 5 5"/>',
  unfold:'<path d="m7 8 5-5 5 5M7 16l5 5 5-5"/>',
  params:'<path d="M9 6h12m-12 6h12M9 18h12"/><rect x="2.5" y="4.7" width="2.6" height="2.6" rx=".4"/><rect x="2.5" y="10.7" width="2.6" height="2.6" rx=".4"/><rect x="2.5" y="16.7" width="2.6" height="2.6" rx=".4"/>',
  back:'<path d="M21 5v7a3 3 0 0 1-3 3H3m6-6-6 6 6 6"/>',
  code:'<path d="m7 7-5 5 5 5m10-10 5 5-5 5M14 4l-4 16"/>',
  info:'<circle cx="12" cy="12" r="9.5"/><path d="M12 11v5m0-9v.4"/>',
  file:'<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zm0 0v6h6M8 12h8m-8 4h5"/>',
  folder:'<path d="M3 5v14a1 1 0 0 0 1 1h16a1 1 0 0 0 1-1V8a1 1 0 0 0-1-1h-8L9 4H4a1 1 0 0 0-1 1Zm0 5h18"/>',
  play:'<path d="M8 6h8c3 0 4 1 5 5l1 6c.4 3-2 4-4 2l-3-3H9l-3 3c-2 2-4.4 1-4-2l1-6c1-4 2-5 5-5zM6 11h4M8 9v4m7-1h.1m2.5-2h.1"/>',
  xml:'<path d="M9 3H6v6l-3 3 3 3v6h3m6-18h3v6l3 3-3 3v6h-3"/>',
  api:'<path d="m7 7-5 5 5 5m10-10 5 5-5 5M14 4l-4 16"/>',
  target:'<circle cx="12" cy="12" r="7.5"/><circle cx="12" cy="12" r="2"/><path d="M12 2v4m0 12v4M2 12h4m12 0h4"/>',
  github:'<path stroke="none" fill="currentColor" d="M12 1a11.2 11.2 0 0 0-3.54 21.82c.56.1.76-.24.76-.54v-2.1c-3.11.67-3.76-1.32-3.76-1.32-.5-1.3-1.25-1.64-1.25-1.64-1.02-.69.08-.68.08-.68 1.12.08 1.72 1.16 1.72 1.16.99 1.71 2.61 1.22 3.25.93.1-.72.4-1.22.71-1.5-2.48-.28-5.09-1.24-5.09-5.53 0-1.22.43-2.22 1.15-3a4 4 0 0 1 .11-2.96s.95-.3 3.08 1.14a10.8 10.8 0 0 1 5.6 0c2.14-1.44 3.08-1.14 3.08-1.14.62 1.53.23 2.67.11 2.96.72.78 1.15 1.78 1.15 3 0 4.3-2.61 5.25-5.1 5.53.4.35.76 1.03.76 2.08v3.07c0 .31.2.65.77.54A11.2 11.2 0 0 0 12 1z"/>'
};
function icon(name, size=18) {
  return `<svg class="icon" aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round">${icons[name]}</svg>`;
}
  function element(tag, value, css) {
    const node = document.createElement(tag);
    if (value) node.textContent = value;
    if (css) node.className = css;
    return node;
  }
  function link(href, value, css) {
    const a = element('a', value, css);
    a.href = href;
    return a;
  }

  const groups = ['play', 'xml', 'api'].map(key => ({key, name: text[key], pages: window.BEPDocs[key + '-' + lang]}));
  const home = {id: 'overview', title: text.title};
  const all = [home, ...groups.flatMap(group => group.pages)];
  const pages = new Map(all.map(page => [page.id, page]));
  const index = new Map();
  const initiallyOpen = new Set();
  let selected;

  const {modules, html, rich} = window.BEPReference;
  const L = (ja,en) => lang==='ja'?ja:en;
  const loc = pair => L(...pair);
  const methods = modules.flatMap(m=>m.methods);
  for(const page of [...modules,...methods]) pages.set(page.id,page);
  const moduleOf = page => modules.find(m=>m===page || m.key===page?.module);
  const search=byId('search'), toc=byId('toc');
  const mobile=matchMedia('(max-width: 860px)');
  function buildHome(container) {
    const cards = element('div', '', 'cards');
    for (const group of groups) {
      const card = link('#' + group.pages[0].id, '', 'card');
      const cap = element('div', '', 'card-title');
      cap.append(element('h2', group.name), element('span', '→', 'arrow'));
      card.insertAdjacentHTML('afterbegin','<span class="card-icon">'+icon(group.key,22)+'</span>');
      card.append(cap, element('p', text[group.key + 'Intro']));
      cards.append(card);
    }
    const editor = element('div', '', 'editor-row');
    editor.insertAdjacentHTML('afterbegin',icon('target',23));
    const help=element('p');
    help.append(link('symbol-editor/index.html?lang=' + lang, text.editor + ' ↗'), ' ', text.editorIntro);
    editor.append(help);
    container.append(cards, editor, element('h2', text.setup));
    const steps = element('dl', '', 'setup');
    for (const key of ['order', 'features', 'manual']) {
      const row = element('div');
      row.append(element('dt', text[key]), element('dd', text[key + 'Text']));
      if (key === 'features') row.lastElementChild.append(' ', link('#xml-features', text.featureList));
      steps.append(row);
    }
    container.append(steps, element('h2', text.sample), link('#xml-story', text.storyGuide), element('p', text.sampleText),
      link(repo + '/blob/main/Modules/CustomReceptionLine/Assets/Examples/CustomReceptionLine/StoryLines.xml', text.viewSample + ' ↗'));
  }

  function normalized(value) { return value.normalize('NFKC').toLowerCase(); }

  function enableApiFilter(content) {
    const groups = [...content.querySelectorAll(':scope > details')];
    if (!groups.length) return;
    const details = [...content.querySelectorAll('details')];
    const methodLinks = Array.from(content.querySelectorAll('.method-link'));
    const types = details.filter(node => node.querySelector(':scope > pre')).map(node => ({
      node, terms: normalized(node.textContent + ' ' + node.closest('.reference > details').firstElementChild.textContent)
    }));
    const label = element('label', text.filter, 'api-filter');
    const input = element('input');
    input.type = 'search';
    label.append(input);
    const empty = element('p', text.noType);
    empty.hidden = true;
    groups[0].before(label, empty);
    let previous;
    input.addEventListener('input', () => {
      const query = normalized(input.value.trim());
      for(const method of methodLinks){
        const target=pages.get(method.hash.slice(1));
        method.hidden=!!query && !termsOf(target).includes(query);
      }
      if (!query) {
        for (const node of details) {
          node.hidden = false;
          if (previous) node.open = previous.has(node);
        }
        previous = null;
        empty.hidden = true;
        return;
      }
      if (!previous) previous = new Set(details.filter(node => node.open));
      const visible = new Set();
      for (const type of types) {
        if (!type.terms.includes(query) && !type.node.querySelector('.method-link:not([hidden])')) continue;
        for (let node = type.node; node; node = node.parentElement.closest('details')) visible.add(node);
      }
      for (const node of details) {
        node.hidden = !visible.has(node);
        node.open = visible.has(node);
      }
      empty.hidden = visible.size > 0;
    });
  }

function highlight(value) {
  const words=/^(public|private|internal|sealed|class|static|void|bool|int|long|float|double|string|object|byte|protected|virtual|readonly|return|null|true|false|new|override|out|in|ref|var|where|struct|abstract|typeof|this|using|if|else|is|as|default|enum|const)$/;
  return value.split(/(\/\/[^\n]*|"(?:\\.|[^"\\])*"|[\w.]+(?=\s*(?:<\w+>)?\()|[a-zA-Z_]\w*|\b\d+(?:\.\d+)?f?)/g).map((s,i,parts)=>{
    const kind=s.startsWith('//')?'comment':s.startsWith('"')?'string':words.test(s)?'keyword':
      /^[A-Za-z_]/.test(s)&&/^\s*(?:<\w+>)?\(/.test(parts[i+1]||'')?'fn':/^[A-Z]/.test(s)?'type':/^\d/.test(s)?'num':'';
    return kind?`<span class="${kind}">${html(s)}</span>`:html(s);
  }).join('');
}
async function copyText(btn,value) {
  try {
    await navigator.clipboard.writeText(value);
  } catch {
    const el=document.createElement('textarea');
    el.value=value; el.style.position='fixed'; el.style.top='-200px';
    document.body.append(el); el.select();
    const ok=document.execCommand('copy'); el.remove();
    if(!ok) { window.prompt(L('コピーしてください','Copy this text'),value);return }
  }
  const original=btn.innerHTML;
  btn.disabled=true;btn.innerHTML=icon('check',16);
  const toast=byId('notice');
  toast.textContent=L('コピーしました','Copied');
  toast.classList.add('visible');
  setTimeout(()=>{btn.innerHTML=original; btn.disabled=false; toast.classList.remove('visible')},1300);
}

  function switchTheme() {
    const dark=document.documentElement.dataset.theme==='dark';
    byId('theme').innerHTML=icon(dark?'sun':'moon',20);
    byId('theme').setAttribute('aria-label',dark ? L('ライトモード','Light theme'):L('ダークモード','Dark theme'));
  }
  function menu(show) {
    byId('choose').hidden=!show;
    byId('lang').setAttribute('aria-expanded',show);
  }
  function drawer(show) {
    const btn=byId('menu-toggle');
    btn.setAttribute('aria-expanded',show);
    btn.innerHTML=icon(show?'close':'menu',22);
    document.body.classList.toggle('drawer',show);
    byId('main').inert=show;
    if(show)revealTopic();
  }

  document.documentElement.lang=lang;
  byId('skip').textContent=text.skip;
  toc.setAttribute('aria-label',text.index);
  byId('pager').setAttribute('aria-label',text.pages);
  byId('menu-toggle').setAttribute('aria-label',text.nav);
  byId('lang').innerHTML=icon('globe',18)+L('日本語','English')+icon('down',14);
  byId(lang).setAttribute('aria-current','true');
  byId(lang).insertAdjacentHTML('beforeend',icon('check',15));
  byId('lang').onclick=()=>menu(byId('choose').hidden);
  document.querySelector('.repo-link').innerHTML=icon('github',19)+'<span>GitHub</span>'+icon('external',14);
  document.querySelector('.brand').insertAdjacentHTML('afterbegin',icon('book',26));
  document.querySelector('.glass').innerHTML=icon('search',19);
  search.placeholder=text.search;
  search.setAttribute('aria-label',text.search);
  switchTheme();
  byId('theme').onclick=()=>{
    const next=document.documentElement.dataset.theme==='dark'?'light':'dark';
    document.documentElement.dataset.theme=next;
    try{localStorage.setItem('bepftu-theme',next)}catch{}
    switchTheme();
  };

  const nameParts=value=>html(value).replace(/(?<=[a-z])(?=[A-Z])|(?<=\.)(?=[A-Z])|(?=\()/g,'<wbr>');
  function topic(page, label=page.title, symbol='', cls='topic'){
    const current=page.id===selected?' aria-current="page"':'';
    return `<a class="${cls}" href="#${page.id}"${current}>${symbol?icon(symbol,18):''}<span>${nameParts(label)}</span></a>`;
  }
  function groupNode(id,label,symbol,children) {
    return `<details data-key="${id}"${initiallyOpen.has(id)?' open':''}><summary>${symbol?icon(symbol):''}<span>${nameParts(label)}</span>${icon('right',15)}</summary><div class="children">${children}</div></details>`;
  }
  function methodGroup(mod,page) {
    const many=mod.types.length>1;
    const rows=mod.types.map(t=>{
      const list=t.methods.map(m=>topic(m,m.label)).join('');
      return many ? groupNode(mod.key+'.'+t.short,t.short,'',list) : list;
    }).join('');
    const open=initiallyOpen.has(mod.id);
    return `<div class="dll-row${moduleOf(page)===mod?' current':''}">${topic(mod,mod.title,'cube')}
      <button class="twist" data-module="${mod.id}" aria-label="${mod.title}" aria-expanded="${open}">${icon(open?'down':'right',16)}</button></div>`+
      (open ? `<div class="children">${rows}</div>`:'');
  }
  function termsOf(page) {
    if(!index.has(page.id)){
      let values=[page.id,page.title];
      if(page.signature) values.push(page.type+'.'+page.name,'BEPFTU.'+page.module+'.dll',page.signature,...page.summary,...Object.values(page.descriptions).flat(),...(page.returns||[]));
      else if(page.feature)values.push(...page.feature,...window.BEPAssemblies[page.key].flatMap(t=>[t.name,...t.members]));
      else {
        const tmp=document.createElement('template');
        tmp.innerHTML=page.html || '';
        values.push(tmp.content.textContent);
        if(page===home)values.push(...Object.values(text));
      }
      index.set(page.id,normalized(values.join(' ')));
    }
    return index.get(page.id);
  }
  function renderIndex() {
    const query=normalized(search.value.trim());
    const page=pages.get(selected);
    if(query) {
      const words=query.split(/\s+/);
      const hits=[...pages.values()].filter(p=>words.every(w=>termsOf(p).includes(w)));
      const score=p=>normalized(p.title)===query?0:normalized(p.title).includes(query)?1:p.signature?2:3;
      hits.sort((a,b)=>score(a)-score(b));
      toc.innerHTML=`<div class="group-title">${L('検索結果','Search results')} · ${hits.length}</div>`+
        (hits.length ? hits.map(p=>`<a class="hit" href="#${p.id}">${icon(p.signature?'code':p.feature?'cube':'file',16)}<span>${nameParts(p.label||p.title)}
          <small>${html(p.signature?'BEPFTU.'+p.module+'.dll · '+p.short:p.feature?loc(p.feature):groups.find(g=>g.pages.includes(p))?.name||text.home)}</small></span></a>`).join('') :
          `<p class="empty">${text.empty}</p>`);
      toc.scrollTop=0;
      return;
    }
    const guides=groups.map(g=>groupNode(g.key,g.name,g.key,g.pages.map(p=>topic(p)).join(''))).join('');
    toc.innerHTML=`<div class="general">${topic(home,text.home,'book')}
      <a class="topic" href="symbol-editor/index.html?lang=${lang}">${icon('target',18)}${text.editor}${icon('external',13)}</a></div>
      <div class="group-title">${L('ガイド','GUIDES')}</div>${guides}
      <div class="group-title dll-label">${L('DLL リファレンス','DLL REFERENCE')}<button id="fold" aria-label="${L('すべて閉じる','Collapse all')}">${icon('fold',16)}</button></div>
      ${modules.map(mod=>methodGroup(mod,page)).join('')}`;
  }
  function revealTopic(){
    const active=toc.querySelector('[aria-current="page"]');
    if(!active || !toc.clientHeight)return;
    const room=toc.getBoundingClientRect(), row=active.getBoundingClientRect();
    if(row.top<room.top+8 || row.bottom>room.bottom-58)toc.scrollTop+=row.top-room.top-(room.height-row.height)/2;
  }
  function snippet(value, label, owner='') {
    const copy=L('コードをコピー','Copy code');
    const source=label==='C#'?highlight(value):html(value);
    return `<div class="snippet"><div class="code-head"><span>${label}</span>${owner?`<span class="owner">${html(owner)}</span>`:''}
      <button class="copy" title="${copy}" aria-label="${copy}">${icon('copy',16)}${L('コピー','Copy')}</button></div>
      <pre><code>${source}</code></pre></div>`;
  }
  function banner(caption, heading, description, symbol) {
    const hero=element('div','','hero'+(heading.length>19?' long':''));
    hero.innerHTML=`<div class="hero-copy"><div class="eyebrow">${icon(symbol,16)}${html(caption)}</div>
      <h1>${nameParts(heading)}</h1>${description?`<p>${html(description)}</p>`:''}</div>`;
    return hero;
  }
  function renderMethod(content,m){
    const argsTitle=L('引数','Parameters'), returnTitle=L('戻り値','Return value');
    const headers=[L('名前','Name'),L('型','Type'),L('説明','Description')];
    const wide=m.params.some(p=>p.type.length>12||p.name.length>13);
    const rows=m.params.map(p=>`<tr>
      <td data-label="${headers[0]}"><code>${html(p.name)}</code></td>
      <td data-label="${headers[1]}"><code>${html(p.type)}</code></td>
      <td data-label="${headers[2]}">${rich(loc(m.descriptions[p.name]))}
        ${p.initial?`<div class="default">${L('既定値','Default')} <code>${html(p.initial)}</code></div>`:''}</td></tr>`).join('');
    const args=rows ? `<div class="table-wrap"><table class="parameters${wide?' stacked':''}">
      <thead><tr>${headers.map(h=>`<th scope="col">${h}</th>`).join('')}</tr></thead>
      <tbody>${rows}</tbody></table></div>` : `<p>${L('引数はありません。','This method takes no arguments.')}</p>`;
    const output=m.result==='void'?L('値を返しません。','No value is returned.'):rich(loc(m.returns));
    const sig=m.signature.length>80 && m.params.length ? m.signature.split('(')[0]+'(\n    '+m.params.map(p=>p.raw).join(',\n    ')+')':m.signature;
    content.innerHTML=`<section><div class="method-title"><span class="function-mark" aria-hidden="true">ƒ</span>
      <h2>${nameParts(m.name)}</h2><button class="square permalink" aria-label="${L('リンクをコピー','Copy link')}">${icon('chain',20)}</button></div>
      <p>${rich(loc(m.summary))}</p>${snippet(sig,'C#',m.type)}</section>
      <section><h2>${icon('params',21)}${argsTitle}</h2>${args}</section>
      <section><h2>${icon('back',21)}${returnTitle}</h2><div class="return"><code>${html(m.result)}</code><span>${output}</span></div></section>`;
    content.querySelector('.permalink').onclick=event=>copyText(event.currentTarget,location.href);
  }
  function renderContent(content,page,section,mod) {
    content.classList.add('reference');
    content.innerHTML=page.html || window.BEPApiIndex(lang,mod.key);
    content.querySelectorAll('table').forEach(table=>{
      const wrap=element('div','','table-wrap');
      table.before(wrap);
      wrap.append(table);
    });
    if(page.id==='api-index'||page.feature) {
      enableApiFilter(content);
      const help=element('p',L('型を開き、メソッド名を選ぶと、動作・引数・戻り値を確認できます。','Open a type and choose a method for its behavior, parameters and return value.'),'tip');
      content.querySelector('.api-filter')?.before(help);
      return;
    }
    content.querySelectorAll('pre').forEach(pre=>{
      const value=pre.textContent;
      const label=value.trim().startsWith('<')?'XML':section.key==='api'?'C#':'Text';
      pre.insertAdjacentHTML('afterend',snippet(value,label));
      pre.remove();
    });
    const related=modules.filter(d=>d.guide===page.id);
    if(!related.length)return;
    if(section.key==='api'){
      // Make inline API references actionable without changing example source.
      const candidates=related.flatMap(m=>m.methods);
      for(const code of content.querySelectorAll('code')){
        if(code.closest('pre,a'))continue;
        const token=code.textContent.split('(')[0].trim();
        const found=candidates.filter(m=>[m.name,m.short+'.'+m.name,m.type+'.'+m.name].includes(token));
        if(found.length!==1)continue;
        const a=link('#'+found[0].id,'','inline-method');
        code.before(a);a.append(code);
      }
    }
    const box=element('div','','related-apis');
    box.append(element('h2',L('関連する API','Related APIs')));
    for(const d of related){
      box.append(link('#'+d.id,d.title+' →','dll-link'));
      if(section.key!=='api') continue;
      for(const t of d.types){
        if(t.methods.every(m=>m.name==='OnInitializeMod')||t.short.startsWith('BEPAccessories_'))continue;
        const fold=element('details');
        fold.append(element('summary',t.name));
        fold.insertAdjacentHTML('beforeend',window.BEPReference.links(t.name,lang));
        box.append(fold);
      }
    }
    content.append(box);
  }

  function pageRail(content, mod, section){
    const headings=Array.from(content.querySelectorAll('h2,h3'));
    const rail=element('aside','','rail');
    const sticky=element('div');
    rail.append(sticky);
    if(headings.length>1) {
      const title=element('h3',L('このページの内容','On this page'));
      title.insertAdjacentHTML('afterbegin',icon('list',17));
      const list=element('div','','toc');
      headings.forEach((h,i)=>{
        const btn=element('button',h.textContent,'toc-link'+(i===0?' active':''));
        btn.onclick=()=>{ h.scrollIntoView();h.tabIndex=-1;h.focus({preventScroll:true}); };
        list.append(btn);
      });
      sticky.append(title,list);
    }
    const other=element('div','','more');
    other.append(element('h3',L('関連ページ','Related pages')));
    const ids=mod?[mod.guide,mod.id,'api-index','api-integration'] :
      [section.pages[0].id,...modules.filter(d=>d.guide===selected).map(d=>d.id),'api-index','overview'];
    for(const id of new Set(ids)){
      if(selected===id)continue;
      const target=pages.get(id);
      other.insertAdjacentHTML('beforeend',topic(target,id==='overview'?text.home:target.title,target.feature?'cube':'book','rail-link'));
    }
    sticky.append(other);
    return rail;
  }
  function trackSection() {
    const headings=document.querySelectorAll('.reading .body h2, .reading .body h3');
    let active=0;
    headings.forEach((h,i)=>{if(h.getBoundingClientRect().top<133)active=i});
    if(window.scrollY>0 && window.scrollY+innerHeight>=document.documentElement.scrollHeight-2)active=headings.length-1;
    document.querySelectorAll('.rail .toc-link').forEach((a,i)=>a.classList.toggle('active',i===active));
  }
  function render(focus=false) {
    selected=location.hash.slice(1)||'overview';
    const page=pages.get(selected);
    const mod=moduleOf(page);
    const section=groups.find(group=>group.pages.includes(page));
    if(section)initiallyOpen.add(section.key);
    if(mod)initiallyOpen.add(mod.id);
    if(page?.signature)initiallyOpen.add(mod.key+'.'+page.short);
    for(const code of ['ja','en']){
      const url=new URL(location.href);
      url.searchParams.set('lang',code);
      byId(code).href=url.href;
    }
    search.value='';
    renderIndex();
    drawer(false);
    const article=byId('page');
    article.replaceChildren();
    document.title=(page?page.title:text.missing)+' | B.E.P Fairy Tech Util';
    if(page===home) {
      article.append(banner('Library of Ruina',text.title,text.intro,'book'));
      buildHome(article);
      article.querySelectorAll(':scope>h2').forEach((h,i)=>h.insertAdjacentHTML('afterbegin',icon(i?'xml':'book',22)));
    } else if(page) {
      const hero=mod?banner('DLL Reference',mod.title,loc(mod.feature),'cube'):banner(section.name,page.title,'',section.key);
      const reading=element('div','','reading');
      const content=element('div','','body');
      if(page.signature)renderMethod(content,page);
      else renderContent(content,page,section,mod);
      reading.append(content,pageRail(content,mod,section));
      article.append(hero,reading);
    } else article.append(element('h1',text.missing),link('#overview',text.back));
    const pager=byId('pager');
    pager.replaceChildren();
    const order=mod?[mod,...mod.methods]:all;
    const current=order.indexOf(page);
    if(current>=0)for(const step of [-1,1]){
      const neighbor=order[current+step];
      if(!neighbor)continue;
      const item=link('#'+neighbor.id,'',step<0?'previous':'next');
      item.append(element('small',step<0?'← '+text.previous:text.next+' →'),element('span',neighbor.label||neighbor.title));
      pager.append(item);
    }
    if(focus)byId('main').focus({preventScroll:true});
    window.scrollTo(0,0);
    if(!mobile.matches)revealTopic();
  }
  byId('skip').onclick=e=>{e.preventDefault();byId('main').focus()};
  byId('menu-toggle').onclick=()=>drawer(!document.body.classList.contains('drawer'));
  byId('shade').onclick=()=>drawer(false);
  mobile.addEventListener('change',()=>drawer(false));
  toc.addEventListener('click',event=>{
    const row=event.target.closest('[data-module]');
    const summary=event.target.closest('summary');
    if(row){
      const id=row.dataset.module;
      if(initiallyOpen.has(id))initiallyOpen.delete(id);else initiallyOpen.add(id);
      renderIndex();
      toc.querySelector('[data-module="'+id+'"]').focus({preventScroll:true});
    } else if(summary) {
      const parent=summary.parentElement;
      if(parent.open)initiallyOpen.delete(parent.dataset.key);else initiallyOpen.add(parent.dataset.key);
    } else if(event.target.closest('#fold')) {
      initiallyOpen.clear();renderIndex();toc.scrollTop=0;
    } else if(event.target.closest('a'))drawer(false);
  });
  search.oninput=()=>{renderIndex();toc.scrollTop=0};
  search.onkeydown=e=>{
    if(e.key==='Enter' && !e.isComposing)toc.querySelector('.hit')?.click();
    if(e.key==='ArrowDown' && !e.isComposing){e.preventDefault();toc.querySelector('a')?.focus()}
  };
  window.addEventListener('keydown',e=>{
    if(e.isComposing)return;
    if(e.key==='Escape'){
      if(!byId('choose').hidden)menu(false);
      else if(search.value) {search.value='';renderIndex();search.focus()}
      else if(mobile.matches && document.body.classList.contains('drawer')){drawer(false);byId('menu-toggle').focus()}
      else search.blur();
    }
    if(e.key==='/' && !e.target.closest('input,textarea')){
      e.preventDefault();if(mobile.matches)drawer(true);
      search.focus();search.select();
    }
  });
  document.addEventListener('click',event=>{
    if(!event.target.closest('.languages'))menu(false);
    const btn=event.target.closest('.copy');
    if(btn)copyText(btn,btn.closest('.snippet').querySelector('code').textContent);
    const a=event.target.closest('a[href^="#"]');
    if(a && a.hash===location.hash && !event.defaultPrevented && !event.metaKey && !event.ctrlKey){
      event.preventDefault();render(true);
    }
  });
  window.addEventListener('hashchange',()=>render(true));
  window.addEventListener('scroll',trackSection,{passive:true});
  document.fonts.ready.then(revealTopic);
  window.addEventListener('resize',()=>{if(!mobile.matches)revealTopic()});
  render();
})();
