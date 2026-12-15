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
    index: 'ドキュメント', search: '機能・操作・APIを検索', empty: '一致する項目がありません。',
    nav: '目次', skip: '本文へ', home: 'はじめに', title: 'プレイ・MOD開発ガイド',
    intro: 'B.E.P Fairy Tech Utilで遊ぶ方は「機能説明」から、自分のMODに機能を取り入れたい方は「XML設定」や「C# API」からお読みください。',
    play: '機能説明', playIntro: '導入と初期設定、ページ探索バトルの始め方、合成やショップの使い方を紹介します。',
    xml: 'XML設定', api: 'C# API', xmlIntro: '自分のMODに独自の接待マップや追加手札、ショップの商品を追加する方法を説明します。',
    apiIntro: '機能ごとに参照するDLLと、スクリプトで使える型やメソッドを検索できます。',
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
    index: 'Documentation', search: 'Search features, controls or APIs', empty: 'No matching topics.',
    nav: 'Contents', skip: 'Skip to content', home: 'Getting started', title: 'Player and modding guide',
    intro: 'Start with Gameplay features to play with B.E.P Fairy Tech Util. To use its features in your own mod, see XML configuration and the C# API.',
    play: 'Gameplay features', playIntro: 'Set up the mod, start a Page Exploration Battle, combine pages and use the shop.',
    xml: 'XML configuration', api: 'C# API', xmlIntro: 'Add reception maps, extra hands and shop products to your mod.',
    apiIntro: 'Find the DLL to reference for each feature and search for types and methods you can use in your scripts.',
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

  document.documentElement.lang = lang;
  byId('index-title').textContent = text.index;
  byId('menu-toggle').textContent = text.nav;
  byId('skip').textContent = text.skip;
  byId('search').placeholder = text.search;
  byId('search').setAttribute('aria-label', text.search);
  byId('pager').setAttribute('aria-label', text.pages);
  byId(lang).setAttribute('aria-current', 'true');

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

  function buildHome(container) {
    const cover = element('div', '', 'cover');
    const tagline = element('div', 'Library of Ruina', 'game');
    cover.append(tagline, element('h1', text.title), element('p', text.intro));
    const cards = element('div', '', 'cards');
    for (const group of groups) {
      const card = link('#' + group.pages[0].id, '', 'card');
      const cap = element('div', '', 'card-title');
      cap.append(element('h2', group.name), element('span', '→', 'arrow'));
      card.append(cap, element('p', text[group.key + 'Intro']));
      cards.append(card);
    }
    const editor = element('p', '', 'tip');
    editor.append(link('symbol-editor/index.html?lang=' + lang, text.editor + ' ↗'), ' ', text.editorIntro);
    container.append(cover, cards, editor, element('h2', text.setup));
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
        if (!type.terms.includes(query)) continue;
        for (let node = type.node; node; node = node.parentElement.closest('details')) visible.add(node);
      }
      for (const node of details) {
        node.hidden = !visible.has(node);
        node.open = visible.has(node);
      }
      empty.hidden = visible.size > 0;
    });
  }

  function matches(page, query) {
    if (!query) return true;
    if (!index.has(page.id)) {
      const tmp = document.createElement('template');
      tmp.innerHTML = page.html || '';
      index.set(page.id, normalized(page.id + ' ' + page.title + ' ' + tmp.content.textContent));
    }
    return index.get(page.id).includes(query);
  }
  function topicLink(page, title) {
    const node = link('#' + page.id, title || page.title, 'topic');
    if (selected === page.id) node.setAttribute('aria-current', 'page');
    return node;
  }
  function renderIndex() {
    const query = normalized(byId('search').value.trim());
    const toc = byId('toc');
    toc.replaceChildren();
    if (!query || matches(home, query)) toc.append(topicLink(home, text.home));
    groups.forEach(group => {
      const results = group.pages.filter(page => matches(page, query) || normalized(group.name).includes(query));
      if (!results.length) return;
      const details = element('details');
      details.open = Boolean(query) || initiallyOpen.has(group.key);
      const summary = element('summary', group.name);
      const list = element('ul');
      for (const page of results) {
        const item = element('li');
        item.append(topicLink(page));
        list.append(item);
      }
      details.append(summary, list);
      summary.addEventListener('click', () => {
        if (!query) {
          if (details.open) initiallyOpen.delete(group.key);
          else initiallyOpen.add(group.key);
        }
      });
      toc.append(details);
    });
    if (!toc.childElementCount) toc.append(element('p', text.empty, 'no-results'));
  }
  function toggleMenu(open) {
    byId('menu-toggle').setAttribute('aria-expanded', String(open));
    byId('sidebar').classList.toggle('open', open);
    if (open) revealTopic();
  }
  function revealTopic() {
    const toc = byId('toc');
    const active = toc.querySelector('[aria-current="page"]');
    if (!active || !toc.clientHeight) return;
    const room = toc.getBoundingClientRect();
    const row = active.getBoundingClientRect();
    if (row.top < room.top || row.bottom > room.bottom) {
      toc.scrollTop += row.top - room.top - (room.height - row.height) / 2;
    }
  }
  const mobile = matchMedia('(max-width: 48rem)');
  function render(focus = false) {
    selected = location.hash.slice(1) || 'overview';
    const page = pages.get(selected);
    const section = groups.find(group => group.pages.some(item => item.id === selected));
    if (section) initiallyOpen.add(section.key);
    else if (!initiallyOpen.size) initiallyOpen.add(groups[0].key);
    for (const code of ['ja', 'en']) {
      const url = new URL(location.href);
      url.searchParams.set('lang', code);
      byId(code).href = url.href;
    }
    byId('search').value = '';
    renderIndex();
    toggleMenu(false);
    const trail = byId('trail');
    trail.replaceChildren(link('#overview', text.index), element('span', '/', 'slash'),
      section && section.pages[0] !== page ? link('#' + section.pages[0].id, section.name) : element('span', section ? section.name : text.home));
    const article = byId('page');
    article.replaceChildren();
    document.title = (page ? page.title : text.missing) + ' | B.E.P Fairy Tech Util';
    if (page === home) buildHome(article);
    else if (page) {
      article.append(element('h1', page.title));
      const content = element('div', '', 'reference');
      content.innerHTML = page.html;
      content.querySelectorAll('table').forEach(table => {
        const wrap = element('div', '', 'table-wrap');
        table.before(wrap);
        wrap.append(table);
      });
      if (page.id === 'api-index') enableApiFilter(content);
      article.append(content);
    } else article.append(element('h1', text.missing), link('#overview', text.back));
    const pager = byId('pager');
    pager.replaceChildren();
    const current = all.indexOf(page);
    if (current >= 0) for (const step of [-1, 1]) {
      const neighbor = all[current + step];
      if (!neighbor) continue;
      const item = link('#' + neighbor.id, '', step < 0 ? 'previous' : 'next');
      item.append(element('small', step < 0 ? '← ' + text.previous : text.next + ' →'), element('span', neighbor.title));
      pager.append(item);
    }
    if (focus) byId('main').focus({preventScroll: true});
    window.scrollTo(0, 0);
    if (!mobile.matches) revealTopic();
  }
  byId('skip').addEventListener('click', event => { event.preventDefault(); byId('main').focus(); });
  byId('menu-toggle').addEventListener('click', () => toggleMenu(!byId('sidebar').classList.contains('open')));
  byId('toc').addEventListener('click', event => {
    if (mobile.matches && event.target.closest('a')) toggleMenu(false);
  });
  byId('search').addEventListener('input', renderIndex);
  window.addEventListener('hashchange', () => render(true));
  window.addEventListener('keydown', event => {
    if (event.key === 'Escape' && mobile.matches && byId('sidebar').classList.contains('open')) {
      toggleMenu(false);
      byId('menu-toggle').focus();
    }
  });
  render();
})();
