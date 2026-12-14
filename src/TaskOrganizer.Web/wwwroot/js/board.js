// Arrastre del tablero con Pointer Events (ratón, táctil y lápiz).
// No mueve nodos que gestiona Blazor: dibuja una copia flotante y una línea de destino,
// e informa al servidor del grupo y las vecinas. El contrato con el HTML son los atributos
// data-note-id, data-zone, data-drop-group y data-drag-handle.

const LONG_PRESS_MS = 300;
const TOUCH_SLOP = 8;
const MOUSE_SLOP = 4;
const EDGE = 72;
const MAX_SPEED = 16;

export function init(root, board) {
  let press = null;
  let drag = null;

  const notesIn = (zone) => [...zone.querySelectorAll('[data-note-id]')];

  function onPointerDown(e) {
    const handle = e.target.closest('[data-drag-handle]');
    if (!handle || e.button !== 0 || press) return;

    const item = handle.closest('[data-note-id]');
    const zone = item?.closest('[data-zone]');
    if (!item || !zone) return;

    press = {
      item, zone,
      pointerId: e.pointerId,
      touch: e.pointerType === 'touch',
      startX: e.clientX, startY: e.clientY,
      x: e.clientX, y: e.clientY,
    };
    // En táctil se exige pulsación larga para no confundir el arrastre con el scroll.
    if (press.touch) press.timer = setTimeout(start, LONG_PRESS_MS);

    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', onUp);
    window.addEventListener('pointercancel', cleanup);
    window.addEventListener('keydown', onEscape, true);
  }

  function onMove(e) {
    if (e.pointerId !== press.pointerId) return;
    press.x = e.clientX;
    press.y = e.clientY;

    if (!drag) {
      const distance = Math.hypot(press.x - press.startX, press.y - press.startY);
      if (press.touch) {
        if (distance > TOUCH_SLOP) cleanup();
        return;
      }
      if (distance <= MOUSE_SLOP) return;
      start();
    }

    e.preventDefault();
    update();
  }

  function start() {
    const rect = press.item.getBoundingClientRect();
    const ghost = press.item.cloneNode(true);
    ghost.removeAttribute('data-note-id');
    ghost.classList.add('drag-ghost');
    ghost.style.width = `${rect.width}px`;

    const indicator = document.createElement('div');
    indicator.className = 'drop-indicator';

    drag = {
      ghost, indicator,
      offsetX: press.startX - rect.left,
      offsetY: press.startY - rect.top,
      group: null,
      frame: requestAnimationFrame(autoScroll),
    };

    document.body.append(ghost, indicator);
    document.body.classList.add('is-dragging');
    press.item.classList.add('drag-source');
    if (press.touch) navigator.vibrate?.(10);
    update();
  }

  function findTarget() {
    const group = document.elementFromPoint(press.x, press.y)?.closest('[data-drop-group]');
    if (!group || !root.contains(group)) return null;

    // Una nota activa solo cae en zonas de activas, y una pospuesta en zonas de pospuestas.
    const zone = group.querySelector(`[data-zone="${press.zone.dataset.zone}"]`);
    const items = notesIn(zone).filter((i) => i !== press.item);
    let index = items.findIndex((i) => {
      const r = i.getBoundingClientRect();
      return press.y < r.top + r.height / 2;
    });
    if (index < 0) index = items.length;
    return { group, zone, items, index };
  }

  function update() {
    drag.ghost.style.transform = `translate(${press.x - drag.offsetX}px, ${press.y - drag.offsetY}px)`;

    const target = findTarget();
    if (drag.group !== target?.group) {
      drag.group?.classList.remove('drop-target');
      target?.group.classList.add('drop-target');
      drag.group = target?.group ?? null;
    }

    if (!target) {
      drag.indicator.style.display = 'none';
      return;
    }

    const zoneRect = target.zone.getBoundingClientRect();
    const next = target.items[target.index];
    const last = target.items[target.items.length - 1];
    const top = next ? next.getBoundingClientRect().top
      : last ? last.getBoundingClientRect().bottom
        : zoneRect.top;

    Object.assign(drag.indicator.style, {
      display: 'block',
      left: `${zoneRect.left}px`,
      width: `${zoneRect.width}px`,
      top: `${top - 1}px`,
    });
  }

  function autoScroll() {
    // En móvil la barra de navegación inferior ocupa parte de la pantalla.
    const bar = window.matchMedia('(max-width: 767px)').matches ? 60 : 0;
    const top = EDGE - press.y;
    const bottom = press.y - (window.innerHeight - bar - EDGE);
    const speed = top > 0 ? -Math.min(MAX_SPEED, top / 4) : bottom > 0 ? Math.min(MAX_SPEED, bottom / 4) : 0;

    if (speed) {
      window.scrollBy(0, speed);
      update();
    }
    drag.frame = requestAnimationFrame(autoScroll);
  }

  function onUp(e) {
    if (e.pointerId !== press.pointerId) return;

    let drop = null;
    if (drag) {
      press.x = e.clientX;
      press.y = e.clientY;
      const target = findTarget();
      const unchanged = target?.zone === press.zone && target.index === notesIn(press.zone).indexOf(press.item);
      if (target && !unchanged) {
        drop = [
          press.item.dataset.noteId,
          Number(target.group.dataset.dropGroup),
          target.items[target.index - 1]?.dataset.noteId ?? null,
          target.items[target.index]?.dataset.noteId ?? null,
        ];
      }
    }

    cleanup();
    if (drop) board.invokeMethodAsync('OnDropAsync', ...drop);
  }

  function onEscape(e) {
    if (e.key === 'Escape' && drag) {
      e.preventDefault();
      cleanup();
    }
  }

  function cleanup() {
    if (!press) return;
    clearTimeout(press.timer);
    window.removeEventListener('pointermove', onMove);
    window.removeEventListener('pointerup', onUp);
    window.removeEventListener('pointercancel', cleanup);
    window.removeEventListener('keydown', onEscape, true);

    if (drag) {
      cancelAnimationFrame(drag.frame);
      drag.ghost.remove();
      drag.indicator.remove();
      drag.group?.classList.remove('drop-target');
      document.body.classList.remove('is-dragging');
      press.item.classList.remove('drag-source');
    }
    press = null;
    drag = null;
  }

  // Una vez iniciado el arrastre, el dedo ya no debe desplazar la página.
  const onTouchMove = (e) => { if (drag) e.preventDefault(); };
  const onContextMenu = (e) => { if (e.target.closest('[data-drag-handle]')) e.preventDefault(); };

  // Alternativa por teclado. Se hace aquí para anular solo Alt+flechas (Alt+izquierda es "Atrás").
  function onKeyDown(e) {
    if (!e.altKey || !e.key.startsWith('Arrow') || e.target.closest('input, textarea, select')) return;
    const item = e.target.closest('[data-note-id]');
    if (!item) return;
    e.preventDefault();
    board.invokeMethodAsync('OnKeyMoveAsync', item.dataset.noteId, e.key);
  }

  root.addEventListener('pointerdown', onPointerDown);
  root.addEventListener('touchmove', onTouchMove, { passive: false });
  root.addEventListener('contextmenu', onContextMenu);
  root.addEventListener('keydown', onKeyDown);
  root.dataset.ready = '';

  return {
    dispose() {
      cleanup();
      delete root.dataset.ready;
      root.removeEventListener('pointerdown', onPointerDown);
      root.removeEventListener('touchmove', onTouchMove);
      root.removeEventListener('contextmenu', onContextMenu);
      root.removeEventListener('keydown', onKeyDown);
    },
  };
}

export function focusNote(root, id) {
  root.querySelector(`[data-note-id="${CSS.escape(id)}"]`)?.focus();
}
