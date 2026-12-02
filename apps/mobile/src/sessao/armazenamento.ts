import * as SecureStore from 'expo-secure-store';
import { Platform } from 'react-native';

/**
 * Guarda pequenos segredos (tokens). No celular usa o armazenamento seguro do sistema
 * (Keychain / Keystore). Na web, que não tem esse recurso, usa o localStorage.
 */
export const armazenamento = {
  async ler(chave: string): Promise<string | null> {
    if (Platform.OS === 'web') {
      try {
        return globalThis.localStorage?.getItem(chave) ?? null;
      } catch {
        return null;
      }
    }
    return SecureStore.getItemAsync(chave);
  },

  async gravar(chave: string, valor: string): Promise<void> {
    if (Platform.OS === 'web') {
      try {
        globalThis.localStorage?.setItem(chave, valor);
      } catch {
        // sem armazenamento: a sessão vale só enquanto a aba estiver aberta
      }
      return;
    }
    await SecureStore.setItemAsync(chave, valor);
  },

  async apagar(chave: string): Promise<void> {
    if (Platform.OS === 'web') {
      try {
        globalThis.localStorage?.removeItem(chave);
      } catch {
        // nada a apagar
      }
      return;
    }
    await SecureStore.deleteItemAsync(chave);
  },
};
