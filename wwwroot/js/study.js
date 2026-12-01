(() => {
  'use strict';

  const session = document.getElementById('study-session');
  const source = document.getElementById('study-templates');
  if (!session || !source) return;

  const flip = document.getElementById('reveal');
  const stage = document.getElementById('study-stage');
  const question = document.getElementById('study-question');
  const answer = document.getElementById('study-answer');
  const status = document.getElementById('study-status');
  const counter = document.getElementById('study-counter');
  const progress = document.getElementById('study-progress');
  const form = document.getElementById('study-rate');
  const previous = document.getElementById('study-prev');
  const next = document.getElementById('study-next');
  const error = document.getElementById('study-error');
  const done = document.getElementById('study-finished');
  const controls = session.querySelector('.live-study-controls');
  const cards = [...source.content.querySelectorAll('[data-card-id]')].map(element => ({
    id: element.dataset.cardId,
    question: element.querySelector('.study-source-question').innerHTML,
    answer: element.querySelector('.study-source-answer').innerHTML
  }));

  if (!cards.length) return;
  const free = session.dataset.mode === 'libre';
  const deckId = session.dataset.deckId;
  let position = free ? Number(session.dataset.startIndex || 0) : 0;
  let phase = free ? 'free' : 'pending';
  let busy = false;

  function changeCard(card, number, total) {
    flip.checked = false;
    question.innerHTML = card.question;
    answer.innerHTML = card.answer;
    window.XTudentCodeColors?.(stage);
    counter.textContent = `${number} de ${total}`;
    progress.style.width = `${Math.round(number / total * 100)}%`;
    if (form) form.elements.namedItem('cardId').value = card.id;
    error.hidden = true;
    if (free) {
      previous.setAttribute('aria-disabled', String(position === 0));
      next.setAttribute('aria-disabled', String(position === cards.length - 1));
      previous.tabIndex = position === 0 ? -1 : 0;
      next.tabIndex = position === cards.length - 1 ? -1 : 0;
      previous.href = `/mazos/${deckId}/estudiar?modo=libre&indice=${position - 1}`;
      next.href = `/mazos/${deckId}/estudiar?modo=libre&indice=${position + 1}`;
      history.replaceState(null, '', `/mazos/${deckId}/estudiar?modo=libre&indice=${position}`);
    } else {
      status.textContent = `Flashcards pendientes hoy: ${cards.length - position}`;
    }
  }

  function render() {
    if (phase === 'free' || phase === 'pending') {
      changeCard(cards[position], position + 1, cards.length);
    }
  }

  function finish() {
    flip.checked = false;
    stage.hidden = true;
    controls.hidden = true;
    if (form) form.hidden = true;
    session.querySelector('.live-session-progress').hidden = true;
    session.querySelector('.live-study-status').hidden = true;
    error.hidden = true;
    done.hidden = false;
  }

  function moveBy(delta) {
    if (!free || busy) return;
    const destination = position + delta;
    if (destination < 0 || destination >= cards.length) return;
    position = destination;
    render();
  }

  if (free) {
    for (const [link, delta] of [[previous, -1], [next, 1]]) {
      link.addEventListener('click', event => {
        event.preventDefault();
        moveBy(delta);
      });
    }
  }

  async function rate(rating) {
    if (free || busy || !flip.checked || phase === 'finished' || !rating) return;

    busy = true;
    form.setAttribute('aria-busy', 'true');
    const buttons = [...form.querySelectorAll('button')];
    for (const button of buttons) button.disabled = true;
    error.hidden = true;
    try {
      const fields = new FormData(form);
      fields.set('rating', rating);
      const result = await fetch(form.action, {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'X-Requested-With': 'XMLHttpRequest' },
        body: fields
      });
      if (!result.ok) {
        if (result.status === 409) throw new Error('El mazo cambió en otra pestaña. Recarga para continuar.');
        throw new Error('No se pudo guardar tu respuesta. Inténtalo otra vez.');
      }
      const saved = await result.json();
      form.elements.namedItem('revision').value = saved.revision;
      const answeredCard = cards[position];
      position += 1;

      if (saved.retryQueued) {
        cards.push(answeredCard);
      }

      if (position >= cards.length) {
        phase = 'finished';
        finish();
      } else render();
    } catch (cause) {
      error.textContent = cause.message || 'No se pudo guardar tu respuesta.';
      error.hidden = false;
    } finally {
      busy = false;
      form.removeAttribute('aria-busy');
      for (const button of buttons) button.disabled = false;
    }
  }

  if (form) {
    form.addEventListener('submit', event => {
      event.preventDefault();
      const submit = event.submitter;
      rate(submit?.value);
    });
  }

  document.addEventListener('keydown', event => {
    if (event.altKey || event.ctrlKey || event.metaKey || event.repeat || phase === 'finished') return;
    const target = event.target;
    const editing = target instanceof Element && (
      target.isContentEditable || target.closest('input, textarea, select, button')
    );
    if (editing) return;

    if (event.code === 'Space' || (event.code === 'Enter' && target instanceof Element && target.matches('.live-flash'))) {
      event.preventDefault();
      flip.checked = !flip.checked;
    } else if (free && event.code === 'ArrowLeft') {
      event.preventDefault();
      moveBy(-1);
    } else if (free && event.code === 'ArrowRight') {
      event.preventDefault();
      moveBy(1);
    } else if (!free && flip.checked && /^Digit[1-4]$/.test(event.code)) {
      event.preventDefault();
      const ratings = { Digit1: 'Again', Digit2: 'Hard', Digit3: 'Good', Digit4: 'Easy' };
      rate(ratings[event.code]);
    }
  });

  render();
})();
