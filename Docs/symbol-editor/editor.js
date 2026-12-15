(() => {
  'use strict';

  const $ = id => document.getElementById(id);
  const canvas = $('canvas');
  const poses = ['front', 'side'];
  const icons = {
    book: 'M12 6Q7 3 2 5V20Q7 18 12 21Q17 18 22 20V5Q17 3 12 6V21',
    globe: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM2 12H22M12 2C6 8 6 16 12 22C18 16 18 8 12 2Z',
    upload: 'M12 16V3M7 8l5-5 5 5M4 15v5h16v-5',
    front: 'M4 10a8 8 0 1 1 16 0v3q0 5-8 9-8-4-8-9ZM9 12v2m6-2v2m-4 3h2',
    side: 'M9 22v-3H6q-2 0-2-2v-3H2l2-5a8.5 8.5 0 1 1 14 8v5M8 10v2M13 12q2-3 3 0t-2 3',
    undo: 'M9 5 3 11l6 6M3 11h11q7 0 7 8',
    redo: 'M15 5l6 6-6 6M21 11H10q-7 0-7 8',
    grid: 'M3 3h18v18H3ZM3 9h18M3 15h18M9 3v18M15 3v18',
    frame: 'M3 7V3h4M17 3h4v4M21 17v4h-4M7 21H3v-4M7 8h10v8H7Z',
    target: 'M20 12A8 8 0 1 1 4 12A8 8 0 1 1 20 12ZM12 1v5M12 18v5M1 12h5M18 12h5M10 12h4M12 10v4',
    eye: 'M1.5 12Q12-4 22.5 12Q12 28 1.5 12ZM15.5 12a3.5 3.5 0 1 1-7 0 3.5 3.5 0 1 1 7 0',
    minus: 'M5 12h14', plus: 'M5 12h14M12 5v14',
    fit: 'M3 9V3h6m6 0h6v6m0 6v6h-6m-6 0H3v-6',
    move: 'M12 2v20m-4-16 4-4 4 4M8 18l4 4 4-4M2 12h20M6 8l-4 4 4 4M18 8l4 4-4 4',
    resize: 'M4 14v6h6M20 10V4h-6M4 20 20 4',
    keyboard: 'M2 5h20v14H2ZM5 9h.3m3 0h.3m3 0h.3m3 0h.3m3 0h.3M5 12h.3m3 0h.3m3 0h.3m3 0h.3m3 0h.3M8 15h8',
    image: 'M5 3h14q2 0 2 2v14q0 2-2 2H5q-2 0-2-2V5q0-2 2-2ZM3 17l5-5 4 4 4-6 5 5M10 8a1.5 1.5 0 1 1-3 0 1.5 1.5 0 0 1 3 0',
    refresh: 'M3 10a9 9 0 0 1 16-3l2 2M21 4v5h-5M21 14a9 9 0 0 1-16 3l-2-2M3 20v-5h5',
    reset: 'M3 5v6h6M3.5 10A9 9 0 1 1 5 18',
    sliders: 'M3 5h4m4 0h10M3 12h11m4 0h3M3 19h5m4 0h9M11 5a2 2 0 1 1-4 0 2 2 0 0 1 4 0M18 12a2 2 0 1 1-4 0 2 2 0 0 1 4 0M12 19a2 2 0 1 1-4 0 2 2 0 0 1 4 0',
    code: 'M7 6l-6 6 6 6M17 6l6 6-6 6M14 3l-4 18',
    edit: 'M3 21l5-1L21 7l-4-4L4 16ZM14 6l4 4M12 21h9',
    copy: 'M9 9h12v12H9ZM5 16H3V3h13v2',
    x: 'M5 5 19 19M5 19 19 5', link: 'M5 19 19 5M7 5h12v12'
  };
  const words = {
    ja: {
      title: '戦闘表象の位置調整', help: '使い方', open: 'PNGを読み込む',
      front: '正面', side: '横向き', undo: '元に戻す (Ctrl+Z)', redo: 'やり直す (Ctrl+Shift+Z)',
      grid: 'グリッド', preview: '枠とグリッドを隠す', canvas: '戦闘表象のプレビュー',
      visibility: '表象を隠して顔を確認', align: '目に合わせる', alignTip: 'PNGの中心を目の基準点に移動',
      minus: '縮小', plus: '拡大', fit: '表象と顔の全体を表示', zoom: '表示を100%に戻す',
      opacity: '不透明度', move: 'ドラッグで移動', resize: '四隅で拡大縮小', keys: '矢印キーで微調整',
      images: '表象画像', transform: '位置とサイズ', sample: 'サンプル', sampleTip: '画像と設定をサンプルに戻す',
      reset: 'リセット', resetTip: '表示中の向きの位置と倍率をリセット', drop: 'ここにPNGをドロップ',
      inherit: '正面の画像を使用', remove: '横向きの画像を外す', base: '外見ID', slot: '装着部位', auto: '自動',
      parts: ['目', '鼻', '頬', '口', '耳', '頭飾り', 'フード', 'マスク', 'ヘルメット'],
      x: '横位置 X', y: '縦位置 Y', scale: '倍率', output: 'XML出力', paths: 'パス設定', copy: 'XMLをコピー',
      copied: 'XMLをコピーしました', manual: '選択したXMLを手動でコピーしてください', format: '出力するタグ',
      icon: '一覧アイコン（任意）', id: '表象ID', name: '表象名', apply: '適用する', close: '閉じる',
      invalid: '読み込めるPNGファイルを選択してください。', badPath: 'Symbols.xml があるフォルダからの相対パスを、拡張子 .png まで入力してください。',
      samePath: '横向きに別の画像を使う場合はパスを分けてください。', required: '表象名を入力してください。',
      pathInfo: '自分のMODの BEPFTU.CustomBattleSymbol フォルダを基準に、PNGのパスを指定します。新しい Symbol には、MOD内で未使用の表象IDと表示名を設定してください。',
      steps: [
        '最初はサンプル画像が表示されます。画像を用意しなくても、移動や拡大縮小を試せます。',
        '作りたい表象の装着部位を選びます。外見IDを指定しない場合は「自動」のままにします。',
        '正面か横向きを選んでPNGを読み込みます。ファイルを画像欄やプレビューにドロップすることもできます。横向きの画像を外すと、正面の画像を共用します。',
        '画像をドラッグして移動し、四隅で倍率を変えます。X は右、Y は上が正の方向で、1 は基準表象の幅です。矢印キーは 0.01、Shift 併用で 0.1 ずつ移動します。',
        '「目に合わせる」でPNGの中心を正面では両目の中点、横向きでは片目の中心に移動します。目のアイコンを押すと顔だけを確認できます。',
        '背景のドラッグとホイールで表示範囲を変えられます。ズームと不透明度は確認用で、XMLには反映されません。',
        '「パス設定」で画像のパスを指定し、自分のMODにPNGを配置します。例えば Images/Eye.png と指定した画像は BEPFTU.CustomBattleSymbol/Images/Eye.png に置きます。',
        'BEPFTU.CustomBattleSymbol/Symbols.xml を開きます。既存の表象なら Image をコピーしてその表象の Image と差し替えます。新しい表象なら Symbol をコピーして BattleSymbols の中に貼り付けます。'
      ],
      notice: '顔は本編の頭部の輪郭と通常時の目（ID 0）をもとにしたガイドです。髪や個別の表情を含む最終表示はゲーム内でご確認ください。画像はこのブラウザー内でのみ処理します。', guide: 'XML設定ガイド'
    },
    en: {
      title: 'Battle Symbol editor', help: 'How to use', open: 'Load PNG', front: 'Front', side: 'Side',
      undo: 'Undo (Ctrl+Z)', redo: 'Redo (Ctrl+Shift+Z)', grid: 'Grid', preview: 'Hide handles and grid',
      visibility: 'Hide the symbol to check the face', align: 'Align eyes', alignTip: 'Move the PNG center to the eye reference',
      canvas: 'Battle Symbol preview', minus: 'Zoom out', plus: 'Zoom in', zoom: 'Reset view to 100%', fit: 'Fit face and symbol',
      opacity: 'Opacity', move: 'Drag to move', resize: 'Drag corners to resize', keys: 'Nudge with arrows',
      images: 'Symbol images', transform: 'Position and size', sample: 'Sample', sampleTip: 'Restore the sample images and settings',
      reset: 'Reset', resetTip: 'Reset position and size for this view', drop: 'Drop a PNG here',
      inherit: 'Using front image', remove: 'Remove side image', base: 'Appearance ID', slot: 'Slot', auto: 'Auto',
      parts: ['Eyes', 'Nose', 'Cheek', 'Mouth', 'Ear', 'Hair accessory', 'Hood', 'Mask', 'Helmet'],
      x: 'X offset', y: 'Y offset', scale: 'Scale', output: 'XML output', paths: 'File paths', copy: 'Copy XML',
      copied: 'Copied XML', manual: 'Copy the selected XML manually', format: 'XML tag',
      icon: 'Inventory icon (optional)', id: 'Symbol ID', name: 'Symbol name', apply: 'Apply', close: 'Close',
      invalid: 'Choose a readable PNG file.', badPath: 'Use a relative PNG path under the Symbols.xml directory.',
      samePath: 'Use different paths for separate front and side files.', required: 'Enter a symbol name.',
      pathInfo: 'Enter PNG paths relative to the BEPFTU.CustomBattleSymbol folder in your mod. For a new Symbol, choose an unused symbol ID in your mod and enter a display name.',
      steps: [
        'The editor opens with sample images. Try moving and resizing them before loading your own PNGs.',
        'Choose the slot for your symbol. Leave Appearance ID on Auto to omit appearanceId.',
        'Select Front or Side and load a PNG. You can also drop a file onto an image row or the preview. Remove the side image to reuse the front PNG.',
        'Drag the image to move it or its corners to resize it. Positive X moves right, positive Y moves up. One unit equals the base symbol width. Arrow keys move by 0.01 or 0.1 with Shift.',
        'Align eyes centers the PNG between the two eyes in front view, or over the visible eye in side view. Toggle the eye icon to see the face alone.',
        'Drag the background to pan and scroll to zoom. Zoom and opacity only affect the preview.',
        'Set the paths under File paths and place the PNGs in your mod. For example, if you enter Images/Eye.png, save the image at BEPFTU.CustomBattleSymbol/Images/Eye.png.',
        'Open BEPFTU.CustomBattleSymbol/Symbols.xml. To update a symbol, copy Image and replace its existing Image tag. For a new symbol, copy Symbol and paste it inside BattleSymbols.'
      ],
      notice: 'The guide uses the base game head outline and normal eye style 0. Check the final appearance with hair and expressions in game. Images are processed locally in your browser.', guide: 'XML configuration guide'
    }
  };

  let lang = new URLSearchParams(location.search).get('lang') === 'en' ? 'en' : 'ja';
  let t = words[lang];
  const defaults = { x: 0, y: 0, scale: 1 };
  const example = () => ({
    slot: 'Eye', base: '', id: 1, name: lang === 'ja' ? '星読みの瞳' : "Stargazer's Eye", icon: '',
    front: { ...defaults, file: { src: 'Stargazer.png', ratio: 264 / 600, path: 'Images/Stargazer.png' } },
    side: { ...defaults, file: { src: 'StargazerSide.png', ratio: 264 / 104, path: 'Images/StargazerSide.png' } }
  });
  let state = example(), pose = 'front';
  let zoom = 1, panX = 0, panY = 0, gesture = null, uploadTarget;
  const pendingLoad = { front: 0, side: 0 };
  let toastTimer;
  const clamp = (n, low, high) => Math.min(high, Math.max(low, n));
  const round = n => Math.round(n * 10000) / 10000;
  const history = [JSON.stringify(state)];
  let cursor = 0;
  const urls = new Set();

  function toast(message) {
    clearTimeout(toastTimer);
    $('status').textContent = message;
    toastTimer = setTimeout(() => { $('status').textContent = ''; }, 3200);
  }
  function commit() {
    const snapshot = JSON.stringify(state);
    if (snapshot === history[cursor]) return;
    history.splice(cursor + 1, Infinity, snapshot);
    if (history.length > 30) history.shift();
    cursor = history.length - 1;
    for (const url of urls) {
      if (!history.some(s => s.includes(url))) {
        URL.revokeObjectURL(url);
        urls.delete(url);
      }
    }
    buttons();
  }
  function travel(delta) {
    if (gesture || !history[cursor + delta]) return;
    for (const key of poses) pendingLoad[key]++;
    const old = state;
    state = JSON.parse(history[cursor += delta]);
    if (JSON.stringify(old[pose]) === JSON.stringify(state[pose]) &&
        (old.slot === state.slot && old.base === state.base)) {
      const other = pose === 'front' ? 'side' : 'front';
      if (JSON.stringify(old[other]) !== JSON.stringify(state[other])) pose = other;
    }
    render();
    const art = $('symbol').getBoundingClientRect(), area = canvas.getBoundingClientRect();
    if (art.left < area.left || art.right > area.right || art.top < area.top || art.bottom > area.bottom - 52) fit();
  }
  function buttons() {
    $('undo').disabled = cursor === 0;
    $('redo').disabled = cursor === history.length - 1;
    $('minus').disabled = zoom <= .05;
    $('plus').disabled = zoom >= 8;
    $('zoom').textContent = (zoom < .01 ? '<1' : Math.round(100 * zoom)) + '%';
  }

  for (const key of poses) {
    const row = document.createElement('div');
    row.className = 'asset';
    row.id = key;
    row.innerHTML = '<button class="choose"><img class="thumb" alt="" draggable="false"><span class="filetext"><span></span><small></small></span></button>' +
      '<button class="replace"><i data-icon="upload"></i></button>';
    if (key === 'side') {
      row.insertAdjacentHTML('beforeend', '<button id="remove" data-tip="remove"><i data-icon="x"></i></button>');
    }
    row.querySelector('.choose').onclick = () => {
      if (pose === key || !state[key].file) choose(key);
      else showPose(key);
    };
    row.querySelector('.replace').onclick = () => choose(key);
    $('files').append(row);
  }

  for (const key of Object.keys(defaults)) {
    const group = document.createElement('div');
    group.className = 'control';
    group.innerHTML = '<label for="' + key + '" data-text="' + key + '"></label>' +
      '<input type="range" id="' + key + 'Range" data-tip="' + key + '" step="0.01">' +
      '<input type="number" id="' + key + '" step="any" inputmode="decimal">';
    $('controls').append(group);
    const field = $(key), slider = $(key + 'Range');
    const isScale = key === 'scale';
    field.min = isScale ? .0001 : -1000;
    field.max = 1000;
    const edit = input => {
      if (!input.validity.valid || !Number.isFinite(input.valueAsNumber)) return;
      state[pose][key] = round(input.valueAsNumber);
      paint();
    };
    slider.oninput = () => edit(slider);
    field.oninput = () => edit(field);
    slider.onchange = field.onchange = () => { commit(); paint(); };
    field.onblur = () => { commit(); field.value = state[pose][key]; };
    field.onkeydown = e => {
      if (e.key === 'Enter') field.blur();
      if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
      e.preventDefault();
      const diff = (e.shiftKey ? .1 : .01) * (e.key === 'ArrowUp' ? 1 : -1);
      field.value = round(clamp(state[pose][key] + diff, Number(field.min), Number(field.max)));
      edit(field);
      commit();
    };
  }
  document.querySelectorAll('[data-icon]').forEach(i => {
    i.innerHTML = '<svg aria-hidden="true" viewBox="0 0 24 24"><path d="' + icons[i.dataset.icon] + '"/></svg>';
  });

  function localize() {
    t = words[lang];
    document.documentElement.lang = lang;
    document.title = t.title + ' | B.E.P Fairy Tech Util';
    $('home').href = '../index.html?lang=' + lang;
    $('docs').href = $('home').href + '#xml-symbols';
    $('lang').querySelector('span').textContent = lang === 'ja' ? 'EN' : '日本語';
    document.querySelectorAll('[data-text]').forEach(n => { n.textContent = t[n.dataset.text]; });
    document.querySelectorAll('[data-tip]').forEach(n => {
      n.title = t[n.dataset.tip];
      n.setAttribute('aria-label', n.title);
    });
    $('steps').replaceChildren(...t.steps.map(s => {
      const li = document.createElement('li');
      li.textContent = s;
      return li;
    }));
    $('slot').replaceChildren(...Object.keys(SYMBOL_ANCHORS).map((key, i) =>
      new Option(lang === 'ja' ? t.parts[i] + ' / ' + key : t.parts[i], key)));
    render();
  }
  $('lang').onclick = () => {
    lang = lang === 'ja' ? 'en' : 'ja';
    const url = new URL(location.href);
    url.searchParams.set('lang', lang);
    try { window.history.replaceState(null, '', url); } catch { /* Local file preview */ }
    localize();
  };
  $('help').onclick = () => $('instructions').showModal();
  document.querySelectorAll('[data-close]').forEach(b => { b.onclick = () => b.closest('dialog').close(); });

  // SymbolAppearance.Fit uses a different mesh center, width and rotation
  // for each pose. Offsets use that width, independent of PNG size and scale.
  function placement() {
    const slot = SYMBOL_ANCHORS[state.slot];
    const anchor = slot[state.base || Object.keys(slot)[0]];
    const [cx, cy, width, angle] = anchor.slice(pose === 'front' ? 0 : 4);
    const { x, y, scale, file } = state[pose];
    const image = file || state.front.file;
    return {
      image, cx, cy, width, angle,
      x: cx + width * x, y: cy + width * y,
      w: width * scale, h: width * scale * image.ratio
    };
  }
  const unit = () => Math.min(canvas.clientWidth / 2.25, (canvas.clientHeight - 53) / 2.18);
  function position() {
    const p = placement();
    const factor = unit() * zoom;
    $('scene').style.transform = 'translate(' + panX + 'px,' + (panY - 22) + 'px)';
    $('scene').style.setProperty('--size', 2 * factor + 'px');
    $('origin').style.left = p.cx * factor + 'px';
    $('origin').style.top = -p.cy * factor + 'px';
    Object.assign($('symbol').style, {
      left: p.x * factor + 'px', top: -p.y * factor + 'px',
      width: p.w * factor + 'px', height: p.h * factor + 'px'
    });
    $('symbol').style.setProperty('--angle', -p.angle + 'deg');
    // When the corner hit areas would cover the entire image, allow a
    // center drag and restore the handles once the view is zoomed in.
    $('symbol').classList.toggle('tiny', Math.hypot(p.w, p.h) * factor < 44);
    if ($('art').getAttribute('src') !== p.image.src) $('art').src = p.image.src;
    buttons();
  }
  function view(level = 1, x = 0, y = 0) {
    // Fit may need to go below the usual 5% minimum for tall side images.
    zoom = Math.min(level, 8);
    panX = x;
    panY = y;
    position();
  }
  $('minus').onclick = () => view(Math.max(.05, zoom / 1.25), panX, panY);
  $('plus').onclick = () => view(zoom * 1.25, panX, panY);
  $('zoom').onclick = () => view();
  function fit() {
    const p = placement(), a = p.angle * Math.PI / 180;
    const cos = Math.abs(Math.cos(a)), sin = Math.abs(Math.sin(a));
    const w = (p.w * cos + p.h * sin) / 2, h = (p.h * cos + p.w * sin) / 2;
    const x0 = Math.min(-.8, p.x - w), x1 = Math.max(.8, p.x + w);
    const y0 = Math.min(-.86, p.y - h), y1 = Math.max(.86, p.y + h);
    const factor = Math.min(unit(), (canvas.clientWidth - 50) / (x1 - x0), (canvas.clientHeight - 98) / (y1 - y0));
    view(factor / unit(), -(x1+x0) / 2 * factor, (y1+y0) / 2 * factor);
  }
  $('fit').onclick = fit;
  canvas.addEventListener('wheel', event => {
    if (event.ctrlKey || event.target.closest('.float')) return;
    event.preventDefault();
    const rect = $('scene').getBoundingClientRect();
    const z = clamp(zoom * (event.deltaY > 0 ? .9 : 1/.9), Math.min(zoom, .05), 8);
    view(z, panX + (event.clientX - rect.x) * (1 - z/zoom), panY + (event.clientY - rect.y) * (1 - z/zoom));
  }, { passive: false });
  for (const [key, toggle] of [['grid','grid'], ['preview','clean']]) {
    $(key).onclick = () => $(key).setAttribute('aria-pressed', canvas.classList.toggle(toggle));
  }
  function progress(input) {
    const ratio = (input.value - input.min) / (input.max - input.min);
    input.style.setProperty('--progress', ratio * 100 + '%');
  }
  $('opacity').oninput = () => {
    $('art').style.opacity = $('opacity').value / 100;
    document.querySelector('.opacity output').value = $('opacity').value + '%';
    progress($('opacity'));
  };
  $('opacity').oninput();
  new ResizeObserver(() => position()).observe(canvas);

  function paint() {
    position();
    for (const key of Object.keys(defaults)) {
      const val = state[pose][key];
      const slider = $(key + 'Range');
      if (document.activeElement !== $(key)) $(key).value = val;
      if (document.activeElement !== slider || !slider.getAttribute('max')) {
        const span = Math.max(key === 'scale' ? 3 : 1, Math.ceil(Math.abs(val)));
        slider.min = key === 'scale' ? .01 : -span;
        slider.max = span;
      }
      slider.value = val;
      progress(slider);
    }
    output();
  }
  function render() {
    document.querySelectorAll('[data-pose]').forEach(button => {
      button.setAttribute('aria-pressed', button.dataset.pose === pose);
    });
    $('guide').src = pose + '.svg';
    $('slot').value = state.slot;
    $('align').hidden = state.slot !== 'Eye';
    const ids = Object.keys(SYMBOL_ANCHORS[state.slot]);
    $('base').replaceChildren(new Option(t.auto + ' (' + ids[0] + ')', ''), ...ids.map(id => new Option(id, id)));
    $('base').value = state.base;
    for (const key of poses) {
      const row = $(key), file = state[key].file;
      row.classList.toggle('selected', key === pose);
      row.querySelector('.thumb').src = (file || state.front.file).src;
      row.querySelector('.filetext span').textContent = t[key];
      row.querySelector('small').textContent = file ? file.path.split('/').pop() : t.inherit;
      row.querySelector('.choose').title = file ? file.path : t.inherit;
      const button = row.querySelector('.replace');
      button.title = t[key] + ' · ' + t.open;
      button.setAttribute('aria-label', button.title);
    }
    $('remove').hidden = !state.side.file;
    paint();
  }
  function showPose(key) {
    if (pose !== key) {
      pose = key;
      render();
      fit();
    }
  }
  document.querySelectorAll('[data-pose]').forEach(b => { b.onclick = () => showPose(b.dataset.pose); });
  $('slot').onchange = () => {
    state.slot = $('slot').value;
    state.base = '';
    commit(); render(); fit();
  };
  $('base').onchange = () => {
    state.base = $('base').value;
    commit(); render(); fit();
  };
  $('reset').onclick = () => {
    Object.assign(state[pose], defaults);
    commit(); paint(); fit();
  };
  $('align').onclick = () => {
    // Midpoint of the two ellipse centers in front.svg, single eye in side.svg.
    const [x, y] = pose === 'front' ? [-.235, -.3075] : [-.414, -.178];
    const p = placement();
    state[pose].x = round((x - p.cx) / p.width);
    state[pose].y = round((y - p.cy) / p.width);
    commit(); paint(); fit();
  };
  function showFaceOnly(hidden) {
    canvas.classList.toggle('face-only', hidden);
    $('visibility').setAttribute('aria-pressed', hidden);
  }
  $('visibility').onclick = () => showFaceOnly(!canvas.classList.contains('face-only'));
  $('opacity').addEventListener('input', () => showFaceOnly(false));
  $('sample').onclick = () => {
    for (const key of poses) pendingLoad[key]++;
    showFaceOnly(false);
    state = example();
    pose = 'front';
    $('opacity').value = 100;
    $('opacity').oninput();
    commit(); render(); view();
  };
  $('undo').onclick = () => travel(-1);
  $('redo').onclick = () => travel(1);
  $('remove').onclick = () => {
    pendingLoad.side++;
    state.side.file = null;
    pose = 'side';
    commit(); render(); fit();
  };

  canvas.addEventListener('pointerdown', e => {
    if (gesture || e.button !== 0 || e.target.closest('.float')) return;
    canvas.focus({ preventScroll: true });
    e.preventDefault();
    const mode = e.target.closest('b') ? 'resizing' : e.target.closest('#symbol') ? 'dragging' : 'panning';
    const rect = $('symbol').getBoundingClientRect();
    const centerX = rect.x + rect.width / 2, centerY = rect.y + rect.height / 2;
    gesture = {
      mode, pointer: e.pointerId, startX: e.clientX, startY: e.clientY, panX, panY,
      distance: Math.max(1, Math.hypot(e.clientX - centerX, e.clientY - centerY)),
      centerX, centerY, px: placement().width * unit() * zoom, initial: { ...state[pose] }
    };
    canvas.classList.add(mode);
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointermove', e => {
    const g = gesture;
    if (g?.pointer !== e.pointerId) return;
    const dx = e.clientX - g.startX, dy = e.clientY - g.startY;
    if (g.mode === 'panning') return view(zoom, g.panX + dx, g.panY + dy);
    const active = state[pose];
    if (g.mode === 'dragging') {
      active.x = round(clamp(g.initial.x + dx / g.px, -1000, 1000));
      active.y = round(clamp(g.initial.y - dy / g.px, -1000, 1000));
    } else {
      const distance = Math.hypot(e.clientX - g.centerX, e.clientY - g.centerY);
      active.scale = round(clamp(g.initial.scale * distance / g.distance, .0001, 1000));
    }
    paint();
  });
  function release(e) {
    if (gesture?.pointer !== e.pointerId) return;
    canvas.classList.remove(gesture.mode);
    gesture = null;
    commit();
  }
  for (const type of ['pointerup','pointercancel','lostpointercapture']) canvas.addEventListener(type, release);
  document.addEventListener('keydown', e => {
    if (gesture || document.querySelector('dialog[open]') || e.target.matches('input,select,textarea')) return;
    const key = e.key.toLowerCase();
    if (e.ctrlKey || e.metaKey) {
      if (key === 'z' || key === 'y') {
        e.preventDefault();
        travel(key === 'z' && !e.shiftKey ? -1 : 1);
      }
      return;
    }
    const direction = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: 1, ArrowDown: -1 }[e.key];
    if (!direction || document.activeElement === $('code')) return;
    e.preventDefault();
    const axis = e.key === 'ArrowLeft' || e.key === 'ArrowRight' ? 'x' : 'y';
    state[pose][axis] = round(clamp(state[pose][axis] + direction * (e.shiftKey ? .1 : .01), -1000, 1000));
    commit(); paint();
  });

  // A PNG stays local. History retains object URLs only while they can be undone.
  function choose(key) {
    uploadTarget = key;
    $('file').value = '';
    $('file').click();
  }
  $('open').onclick = () => choose(pose);
  $('file').onchange = () => loadPng($('file').files[0], uploadTarget || pose);

  async function loadPng(file, key) {
    if (!file) return;
    const request = ++pendingLoad[key];
    const src = URL.createObjectURL(file);
    try {
      const signature = new Uint8Array(await file.slice(0, 8).arrayBuffer());
      if (signature.join() !== '137,80,78,71,13,10,26,10') throw new Error();
      const png = new Image();
      png.src = src;
      await png.decode();
      if (request !== pendingLoad[key]) return;
      const name = file.name.replace(/[\\/:*?"<>|\x00-\x1f]/g, '_').trim();
      const filename = /\.png$/i.test(name) ? name : name + '.png';
      const previous = state[key].file;
      const folder = previous ? previous.path.slice(0, previous.path.lastIndexOf('/') + 1) : 'Images/';
      const path = previous?.filename === filename ? previous.path : folder + filename;
      if (key === 'front') {
        if (state.side.file?.src === 'StargazerSide.png') state.side.file = null;
        if (!state.customName) state.name = name.replace(/\.png$/i, '') || 'Symbol';
      }
      const other = state[key === 'front' ? 'side' : 'front'].file;
      const conflict = other && path.toLowerCase() === other.path.toLowerCase();
      const resolvedPath = conflict ? path.slice(0, -4) + (key === 'front' ? 'Front' : 'Side') + '.png' : path;
      state[key].file = { src, filename, path: resolvedPath, ratio: png.naturalHeight / png.naturalWidth };
      urls.add(src);
      showFaceOnly(false);
      if ($('opacity').value === '0') {
        $('opacity').value = 100;
        $('opacity').oninput();
      }
      pose = key;
      commit(); render(); fit();
      if (conflict) toast(t.samePath + ' ' + resolvedPath);
    } catch {
      if (request === pendingLoad[key]) toast(t.invalid);
    } finally {
      if (!urls.has(src)) URL.revokeObjectURL(src);
    }
  }
  for (const element of [canvas, $('front'), $('side')]) {
    element.ondragover = e => {
      e.preventDefault();
      if (e.dataTransfer.types.includes('Files')) element.classList.add('over');
    };
    element.ondragleave = e => {
      if (!element.contains(e.relatedTarget)) element.classList.remove('over');
    };
    element.ondrop = e => {
      e.preventDefault();
      element.classList.remove('over');
      loadPng(e.dataTransfer.files[0], element === canvas ? pose : element.id);
    };
  }
  document.addEventListener('dragover', e => e.preventDefault());
  document.addEventListener('drop', e => e.preventDefault());
  document.addEventListener('paste', e => {
    if (!document.querySelector('dialog[open]') && e.clipboardData.files.length) loadPng(e.clipboardData.files[0], pose);
  });

  function escapeXml(s) {
    return s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
  }
  function output() {
    const { slot, base, id, name, front: f, side: s, icon } = state;
    const lines = ['<Image path="' + escapeXml(f.file.path) + '"'];
    if (s.file) lines[0] += ' side="' + escapeXml(s.file.path) + '"';
    if (icon) lines[0] += ' icon="' + escapeXml(icon) + '"';
    lines.push('  x="' + f.x + '" y="' + f.y + '" scale="' + f.scale + '"',
      '  sideX="' + s.x + '" sideY="' + s.y + '" sideScale="' + s.scale + '"/>');
    let xml = lines.join('\n');
    if ($('format').value === 'symbol') {
      xml = '<Symbol id="' + id + '" position="' + slot + '"' + (base ? ' appearanceId="' + base + '"' : '') +
        '>\n  <Name>' + escapeXml(name) + '</Name>\n  ' + lines.join('\n  ') + '\n</Symbol>';
    }
    const code = $('code').firstElementChild;
    // Never treat pasted paths, names or XML as HTML.
    code.replaceChildren(...xml.split(/("[^"]*"|<\/?(?:Image|Symbol|Name)\b)/g).map(part => {
      if (!part.startsWith('"') && !part.startsWith('<')) return part;
      const tag = document.createElement(part.startsWith('"') ? 'span' : 'strong');
      tag.textContent = part;
      return tag;
    }));
  }
  $('format').onchange = output;
  $('copy').onclick = async () => {
    const code = $('code').firstElementChild;
    try {
      await navigator.clipboard.writeText(code.textContent);
    } catch {
      const selection = window.getSelection();
      selection.selectAllChildren(code);
      if (!document.execCommand('copy')) return toast(t.manual);
      selection.removeAllRanges();
    }
    toast(t.copied);
  };

  $('settings').onclick = () => {
    $('pathFront').value = state.front.file.path;
    $('pathSide').value = state.side.file?.path || '';
    $('pathSide').disabled = !state.side.file;
    $('pathSide').placeholder = t.inherit;
    for (const key of ['icon','id','name']) $(key).value = state[key];
    for (const input of $('paths').querySelectorAll('input')) input.setCustomValidity('');
    $('pathDialog').showModal();
  };
  $('paths').oninput = () => {
    for (const input of $('paths').querySelectorAll('input')) input.setCustomValidity('');
  };
  $('paths').onsubmit = e => {
    e.preventDefault();
    for (const key of ['pathFront','pathSide','icon']) {
      const input = $(key);
      const path = input.value.trim().replaceAll('\\', '/');
      input.value = path;
      if (!input.disabled && (path || input.required) && (!/\.png$/i.test(path) ||
          /[:*?"<>|\x00-\x1f]/.test(path) || path.split('/').some(p =>
            !p || /[. ]$/.test(p) || /^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)/i.test(p)))) {
        input.setCustomValidity(t.badPath);
      }
    }
    if (state.side.file && $('pathSide').value.toLowerCase() === $('pathFront').value.toLowerCase())
      $('pathSide').setCustomValidity(t.samePath);
    $('name').value = $('name').value.replace(/[\x00-\x08\x0b\x0c\x0e-\x1f\ufffe\uffff]/g, '').trim();
    if (!$('name').value) $('name').setCustomValidity(t.required);
    if (!$('paths').reportValidity()) return;
    state.front.file.path = $('pathFront').value;
    if (state.side.file) state.side.file.path = $('pathSide').value;
    if (state.name !== $('name').value.trim()) state.customName = true;
    state.name = $('name').value.trim();
    state.id = $('id').valueAsNumber;
    state.icon = $('icon').value;
    $('pathDialog').close();
    commit(); render();
  };
  localize();
})();
