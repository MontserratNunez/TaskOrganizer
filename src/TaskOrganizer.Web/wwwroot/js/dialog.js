// showModal aporta foco atrapado, tecla Esc y fondo inerte sin librerías.
export function show(dialog) {
  if (!dialog.open) {
    dialog.showModal();
  }
}

export function close(dialog) {
  if (dialog.open) {
    dialog.close();
  }
}
