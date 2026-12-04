import Ionicons from '@expo/vector-icons/Ionicons';
import type { ComponentProps } from 'react';

export type NomeIcone = ComponentProps<typeof Ionicons>['name'];

/**
 * Ícones do app (Ionicons, que vem com o Expo; o protótipo usava Bootstrap Icons).
 * Equivalentes usados: house → home, arrow-left-right → swap-horizontal, signpost → trail-sign,
 * person-circle → person-circle, bell → notifications, question-circle → help-circle,
 * percent → trending-down/percent, scissors → cut, life-preserver → help-buoy, stars → sparkles.
 */
export function Icone({ nome, tamanho = 20, cor }: { nome: NomeIcone; tamanho?: number; cor: string }) {
  return <Ionicons name={nome} size={tamanho} color={cor} />;
}

/** Ícone de cada categoria: a API manda o nome do Bootstrap Icons (como no protótipo); aqui vira o Ionicons. */
const DAS_CATEGORIAS: Record<string, NomeIcone> = {
  'bi-arrow-left-right': 'swap-horizontal-outline',
  'bi-bag': 'bag-outline',
  'bi-bag-heart': 'bag-handle-outline',
  'bi-bank': 'business-outline',
  'bi-bank2': 'business-outline',
  'bi-basket': 'basket-outline',
  'bi-briefcase': 'briefcase-outline',
  'bi-cash-coin': 'cash-outline',
  'bi-bus-front': 'bus-outline',
  'bi-car-front': 'car-outline',
  'bi-cart': 'cart-outline',
  'bi-controller': 'game-controller-outline',
  'bi-credit-card': 'card-outline',
  'bi-credit-card-2-back': 'card-outline',
  'bi-dice-5': 'dice-outline',
  'bi-graph-up': 'trending-up-outline',
  'bi-heart-pulse': 'pulse-outline',
  'bi-house': 'home-outline',
  'bi-lightning': 'flash-outline',
  'bi-mortarboard': 'school-outline',
  'bi-people': 'people-outline',
  'bi-percent': 'flame-outline',
  'bi-phone': 'phone-portrait-outline',
  'bi-play-btn': 'play-circle-outline',
  'bi-plus-circle': 'add-circle-outline',
  'bi-safe': 'lock-closed-outline',
  'bi-sun': 'sunny-outline',
  'bi-piggy-bank': 'wallet-outline',
  'bi-gift': 'gift-outline',
  'bi-qr-code': 'qr-code-outline',
  'bi-bicycle': 'bicycle-outline',
  'bi-tv': 'tv-outline',
  'bi-grid': 'apps-outline',
  'bi-box-seam': 'cube-outline',
  'bi-cup-hot': 'cafe-outline',
  'bi-send': 'paper-plane-outline',
  'bi-stars': 'sparkles-outline',
  'bi-three-dots': 'ellipsis-horizontal',
};

/** O ícone de uma categoria: "bi-..." (as do catálogo) ou "io:<nome>" (as criadas no app, já no Ionicons). */
export function iconeDaCategoria(icone: string | null | undefined): NomeIcone {
  if (icone?.startsWith('io:')) {
    const nome = icone.slice(3);
    if (nome in Ionicons.glyphMap) return nome as NomeIcone;
  }
  return (icone && DAS_CATEGORIAS[icone]) || 'help-circle-outline';
}

/** "#e05252" → "rgba(224, 82, 82, 0.16)": o fundo suave do quadrado do ícone na cor da categoria. */
export function corSuave(hex: string, alfa = 0.16): string {
  const m = /^#?([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(hex);
  if (!m) return 'rgba(127, 127, 127, 0.16)';
  return `rgba(${parseInt(m[1], 16)}, ${parseInt(m[2], 16)}, ${parseInt(m[3], 16)}, ${alfa})`;
}
