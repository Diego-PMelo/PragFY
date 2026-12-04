import { useColorScheme } from 'react-native';
import { create } from 'zustand';

import { armazenamento } from '@/sessao/armazenamento';

/** Cores do PragFy, as mesmas do protótipo (prototipo/css/app.css). */
const base = {
  primaria: '#120e48',
  /** Azul dos botões (--accent do protótipo). */
  destaqueForte: '#0426b0',
  destaque: '#3355ff',
  verde: '#1d9e63',
  vermelho: '#e05252',
  ambar: '#f59e0b',
  violeta: '#8b5cf6',
  // Fundos dos quadrados de ícone e dos avisos
  verdeSuave: 'rgba(29, 158, 99, 0.16)',
  verdeBorda: 'rgba(29, 158, 99, 0.35)',
  vermelhoSuave: 'rgba(224, 82, 82, 0.16)',
  vermelhoBorda: 'rgba(224, 82, 82, 0.35)',
  azulBorda: 'rgba(51, 85, 255, 0.35)',
  ambarSuave: 'rgba(245, 158, 11, 0.14)',
  ambarBorda: 'rgba(245, 158, 11, 0.35)',
  violetaSuave: 'rgba(139, 92, 246, 0.2)',
  violetaBorda: 'rgba(139, 92, 246, 0.35)',
};

export const Cores = {
  escuro: {
    ...base,
    fundo: '#0d0b26',
    cartao: '#16133c',
    input: '#1f1c4a',
    elevado: '#221e55',
    texto: '#f0eeff',
    texto2: '#b8b5d8',
    apagado: '#7a779a',
    borda: 'rgba(255, 255, 255, 0.09)',
    destaqueSuave: 'rgba(51, 85, 255, 0.16)',
    /** Texto de link e aba ativa. */
    link: '#5b78ff',
    violetaTexto: '#c4b0ff',
    // No escuro a sombra não aparece e só suja a borda: a separação fica com a borda fina
    sombra: 'none',
  },
  claro: {
    ...base,
    fundo: '#f0f2f8',
    cartao: '#ffffff',
    input: '#ffffff',
    elevado: '#eef0fb',
    texto: '#1a1840',
    texto2: '#4a4870',
    apagado: '#6c6a8a',
    borda: '#e2e4f0',
    destaqueSuave: 'rgba(4, 38, 176, 0.1)',
    link: '#0426b0',
    violetaTexto: '#6d3fe0',
    sombra: '0px 2px 12px rgba(18, 14, 72, 0.06)',
  },
};

export type Paleta = typeof Cores.escuro;

/** Degradês dos cartões de destaque (CSS, que o React Native 0.88 desenha sem biblioteca nativa). */
export const Degrades = {
  azul: 'linear-gradient(135deg, #0426b0 0%, #1e1870 60%, #120e48 100%)',
  vermelho: 'linear-gradient(135deg, #b42323 0%, #6e1a3c 55%, #2a1048 100%)',
  verde: 'linear-gradient(135deg, #0f6b45 0%, #134e4a 55%, #1e1870 100%)',
  violeta: 'linear-gradient(135deg, #2b1a7a 0%, #1e1870 50%, #0f2a9e 100%)',
  avatar: 'linear-gradient(135deg, #3355ff, #8b5cf6)',
  ia: 'linear-gradient(90deg, rgba(139, 92, 246, 0.22), rgba(51, 85, 255, 0.12))',
};

/** Sombra colorida de cada degradê (o "brilho" do cartão de destaque). */
export const BrilhoDoDegrade: Record<keyof typeof Degrades, string> = {
  azul: '0px 14px 30px rgba(4, 38, 176, 0.35)',
  vermelho: '0px 14px 30px rgba(180, 35, 35, 0.3)',
  verde: '0px 14px 30px rgba(15, 107, 69, 0.3)',
  violeta: '0px 14px 30px rgba(60, 30, 160, 0.35)',
  avatar: 'none',
  ia: 'none',
};

/** Raio padrão dos cartões. */
export const RAIO = 18;

/** Tema escolhido na aba Conta. Fica no aparelho, não na conta: cada celular pode ter o seu. */
export type Tema = 'sistema' | 'claro' | 'escuro';

const CHAVE_TEMA = 'pragfy.tema';

export const useTema = create<{ tema: Tema; carregar: () => Promise<void>; escolher: (tema: Tema) => Promise<void> }>((set) => ({
  tema: 'sistema',
  async carregar() {
    const salvo = await armazenamento.ler(CHAVE_TEMA);
    if (salvo === 'claro' || salvo === 'escuro' || salvo === 'sistema') set({ tema: salvo });
  },
  async escolher(tema) {
    set({ tema });
    await armazenamento.gravar(CHAVE_TEMA, tema);
  },
}));

/** true quando o app está no tema escuro (pela escolha do usuário ou pelo sistema). */
export function useEscuro(): boolean {
  const sistema = useColorScheme();
  const tema = useTema((s) => s.tema);
  return tema === 'sistema' ? sistema !== 'light' : tema === 'escuro';
}

export function useCores(): Paleta {
  return useEscuro() ? Cores.escuro : Cores.claro;
}

/**
 * Os destinos do dinheiro que entra, com a mesma cor e o mesmo nome em todas as telas.
 * A API manda o id (ContasDaVida, Servicos...); o app só dá nome e cor.
 */
export const DESTINOS = {
  ContasDaVida: { nome: 'Contas da vida', cor: '#3355ff', icone: 'home-outline', descricao: 'Moradia, contas, mercado, transporte, saúde, educação' },
  Servicos: { nome: 'Serviços', cor: '#06b6d4', icone: 'grid-outline', descricao: 'Delivery, transporte por app, streaming, compras online' },
  Transacoes: { nome: 'Transações', cor: '#8b5cf6', icone: 'swap-horizontal-outline', descricao: 'Pix, TED e compras no débito (fora os serviços online)' },
  Outros: { nome: 'Outros', cor: '#f59e0b', icone: 'bag-handle-outline', descricao: 'Restaurantes, lazer, roupas (fora do débito) e o que ainda não tem grupo' },
  Dividas: { nome: 'Dívidas', cor: '#e05252', icone: 'card-outline', descricao: 'Fatura do cartão, parcelas, juros e tarifas' },
  Investido: { nome: 'Investido', cor: '#1d9e63', icone: 'trending-up', descricao: 'Caixinha e investimentos' },
  FicouNaConta: { nome: 'Ficou na conta', cor: '#7a779a', icone: 'wallet-outline', descricao: 'O que sobrou' },
} as const;

export type IdDestino = keyof typeof DESTINOS;
