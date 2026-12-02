/**
 * Versão web: o navegador não recebe o push do PragFy, e os avisos continuam no início.
 * No Android e no iOS, o Metro usa o push.native.ts.
 */
export function usePush() {}

export async function removerDispositivo() {}

export function pushDisponivel(): boolean {
  return false;
}

export async function ligarPush(): Promise<boolean> {
  return false;
}
