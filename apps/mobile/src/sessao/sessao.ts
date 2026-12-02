import { create } from 'zustand';

import { armazenamento } from './armazenamento';

const CHAVE = 'pragfy.sessao';

export type Tokens = {
  accessToken: string;
  refreshToken: string;
  /** Momento (ms desde 1970) em que o accessToken expira. */
  expiraEm: number;
};

/** Resposta de /api/auth/login e /api/auth/refresh (ASP.NET Core Identity). */
export type RespostaToken = { accessToken: string; refreshToken: string; expiresIn: number | string };

type Sessao = {
  tokens: Tokens | null;
  carregada: boolean;
  carregar: () => Promise<void>;
  entrar: (r: RespostaToken) => Promise<void>;
  sair: () => Promise<void>;
};

export const useSessao = create<Sessao>((set) => ({
  tokens: null,
  carregada: false,

  async carregar() {
    const salvo = await armazenamento.ler(CHAVE);
    let tokens: Tokens | null = null;
    try {
      tokens = salvo ? (JSON.parse(salvo) as Tokens) : null;
    } catch {
      tokens = null;
    }
    set({ tokens, carregada: true });
  },

  async entrar(r) {
    const tokens: Tokens = {
      accessToken: r.accessToken,
      refreshToken: r.refreshToken,
      expiraEm: Date.now() + Number(r.expiresIn) * 1000,
    };
    await armazenamento.gravar(CHAVE, JSON.stringify(tokens));
    set({ tokens });
  },

  async sair() {
    await armazenamento.apagar(CHAVE);
    set({ tokens: null });
  },
}));
