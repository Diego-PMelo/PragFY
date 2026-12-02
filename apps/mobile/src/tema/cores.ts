import { useColorScheme } from 'react-native';

/** Cores do PragFy, as mesmas do protótipo (prototipo/css/app.css). */
const base = {
  primaria: '#120e48',
  destaque: '#3355ff',
  verde: '#1d9e63',
  vermelho: '#e05252',
  ambar: '#f59e0b',
  violeta: '#8b5cf6',
};

export const Cores = {
  escuro: {
    ...base,
    fundo: '#0d0b26',
    cartao: '#16133c',
    elevado: '#221e55',
    texto: '#f0eeff',
    texto2: '#b8b5d8',
    apagado: '#7a779a',
    borda: 'rgba(255, 255, 255, 0.09)',
  },
  claro: {
    ...base,
    fundo: '#f0f2f8',
    cartao: '#ffffff',
    elevado: '#eef0fb',
    texto: '#1a1840',
    texto2: '#4a4870',
    apagado: '#6c6a8a',
    borda: '#e2e4f0',
  },
};

export type Paleta = typeof Cores.escuro;

export function useCores(): Paleta {
  return useColorScheme() === 'light' ? Cores.claro : Cores.escuro;
}
