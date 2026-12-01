(() => {
  'use strict';

  const matching = { ')': '(', ']': '[', '}': '{' };
  const openings = '([{';
  const closings = ')]}';
  const operators = '+-*/%=!<>|&^~?:';
  const punctuation = ',;.';

  function paint(block) {
    if (block.dataset.xtColors === '1') return;
    const input = block.textContent || '';
    if (!input || input.length > 16000) return;

    const fragment = document.createDocumentFragment();
    const levels = [];
    let rawFrom = 0;
    let i = 0;

    function plain(to) {
      if (to > rawFrom) fragment.appendChild(document.createTextNode(input.slice(rawFrom, to)));
    }

    function token(end, kind) {
      plain(i);
      const element = document.createElement('span');
      element.className = `xt-code-${kind}`;
      element.textContent = input.slice(i, end);
      fragment.appendChild(element);
      i = end;
      rawFrom = i;
    }

    while (i < input.length) {
      const char = input[i];
      const next = input[i + 1];

      if (input.startsWith('<!--', i)) {
        const close = input.indexOf('-->', i + 4);
        token(close < 0 ? input.length : close + 3, 'comment');
        continue;
      }
      if (char === '/' && next === '*') {
        const close = input.indexOf('*/', i + 2);
        token(close < 0 ? input.length : close + 2, 'comment');
        continue;
      }
      if (char === '/' && next === '/') {
        const close = input.indexOf('\n', i + 2);
        token(close < 0 ? input.length : close, 'comment');
        continue;
      }
      if (char === '-' && next === '-' && (i === 0 || /\s/.test(input[i - 1]))) {
        const close = input.indexOf('\n', i + 2);
        token(close < 0 ? input.length : close, 'comment');
        continue;
      }
      if (char === '#' && (i === 0 || input[i - 1] === '\n') && !input.startsWith('#include', i)) {
        const close = input.indexOf('\n', i + 1);
        token(close < 0 ? input.length : close, 'comment');
        continue;
      }

      if (char === '"' || char === "'" || char === '`') {
        let end = i + 1;
        while (end < input.length) {
          if (input[end] === '\\') { end += 2; continue; }
          if (input[end] === char) { end++; break; }
          if (char !== '`' && input[end] === '\n') break;
          end++;
        }
        token(Math.min(end, input.length), 'string');
        continue;
      }

      if (openings.includes(char)) {
        const level = levels.length % 3;
        token(i + 1, `bracket xt-code-level-${level}`);
        levels.push(char);
        continue;
      }
      if (closings.includes(char)) {
        const matchesLast = levels.at(-1) === matching[char];
        const level = matchesLast ? (levels.length - 1) % 3 : levels.length % 3;
        token(i + 1, `bracket xt-code-level-${level}`);
        if (matchesLast) levels.pop();
        continue;
      }

      if (/\d/.test(char) && (i === 0 || !/[\w$#]/.test(input[i - 1]))) {
        const result = /^(?:0[xX][\da-fA-F_]+|\d[\d_]*(?:\.\d[\d_]*)?(?:[eE][+-]?\d[\d_]*)?)/.exec(input.slice(i));
        if (result) { token(i + result[0].length, 'number'); continue; }
      }

      if (punctuation.includes(char)) { token(i + 1, 'punctuation'); continue; }
      if (operators.includes(char)) {
        let end = i + 1;
        while (end < input.length && operators.includes(input[end])) end++;
        token(end, 'operator');
        continue;
      }
      i++;
    }

    plain(input.length);
    block.replaceChildren(fragment);
    block.dataset.xtColors = '1';
  }

  window.XTudentCodeColors = container => {
    if (!container) return;
    container.querySelectorAll('.live-markdown pre code').forEach(paint);
  };
})();
