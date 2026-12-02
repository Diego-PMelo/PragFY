import { router } from 'expo-router';
import { Text, View } from 'react-native';

import { useIA } from '@/api/consultas';
import { Aviso, Botao } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

/** Selo "IA" para o que a IA escreveu. */
export function SeloIA({ texto = 'IA' }: { texto?: string }) {
  const cores = useCores();
  return (
    <View
      style={{
        alignSelf: 'flex-start',
        backgroundColor: cores.violetaSuave,
        borderColor: cores.violetaBorda,
        borderWidth: 1,
        borderRadius: 999,
        paddingHorizontal: 10,
        paddingVertical: 3,
      }}>
      <Text style={[fonte('600'), { color: cores.violetaTexto, fontSize: 11 }]}>✦ {texto}</Text>
    </View>
  );
}

/**
 * Nas telas de IA, quando ela está desligada (no servidor ou pelo usuário). Os links para essas telas
 * somem do app, mas um aviso antigo ou um link salvo ainda pode abrir uma delas. Devolve null se a IA estiver ligada.
 */
export function AvisoIaDesligada() {
  const ia = useIA();
  if (ia.carregando || ia.ligada) return null;
  return (
    <>
      <Aviso tipo="info">
        {ia.disponivel ? 'A inteligência artificial está desligada nas suas configurações.' : 'A inteligência artificial não está disponível neste servidor.'}
      </Aviso>
      <Botao titulo="Abrir configurações" tipo="secundario" onPress={() => router.replace('/conta')} />
    </>
  );
}
