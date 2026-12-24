export function openDialog(dialogEl) {
  if (!dialogEl) return;
  if (!dialogEl.dataset.lightDismissBound) {
    dialogEl.dataset.lightDismissBound = '1';
    if (!('closedBy' in HTMLDialogElement.prototype)) {
      let pressedOutside = false;
      const isOutside = (e) => {
        const r = dialogEl.getBoundingClientRect();
        return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom;
      };
      dialogEl.addEventListener('pointerdown', (e) => { pressedOutside = isOutside(e); });
      dialogEl.addEventListener('pointerup', (e) => {
        if (pressedOutside && isOutside(e)) dialogEl.close();
      });
    }
  }
  if (!dialogEl.open) {
    dialogEl.showModal();
  }
}

export function closeDialog(dialogEl) {
  if (dialogEl && dialogEl.open) {
    dialogEl.close();
  }
}
