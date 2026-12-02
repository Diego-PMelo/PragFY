import {
  Inter_400Regular,
  Inter_500Medium,
  Inter_600SemiBold,
  Inter_700Bold,
  Inter_800ExtraBold,
} from '@expo-google-fonts/inter';

/** Arquivos da Inter, a fonte do protótipo. Carregados no _layout antes de a splash sumir. */
export const FontesInter = { Inter_400Regular, Inter_500Medium, Inter_600SemiBold, Inter_700Bold, Inter_800ExtraBold };

export type Peso = '400' | '500' | '600' | '700' | '800';

const familia: Record<Peso, string> = {
  '400': 'Inter_400Regular',
  '500': 'Inter_500Medium',
  '600': 'Inter_600SemiBold',
  '700': 'Inter_700Bold',
  '800': 'Inter_800ExtraBold',
};

/**
 * Estilo da Inter no peso pedido: `{ ...fonte('700'), fontSize: 15 }`.
 * Com fonte própria, o Android ignora o fontWeight; cada peso é uma família.
 */
export function fonte(peso: Peso = '400') {
  return { fontFamily: familia[peso] };
}
