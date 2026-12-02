import { router } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text, View } from 'react-native';

import { Icone, type NomeIcone } from '@/componentes/icone';
import { Botao, Tela } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

/** Os 3 slides do protótipo (prototipo/js/screens.js), sem citar a IA: ela pode estar desligada. */
const SLIDES: { titulo: string; texto: string; icone: NomeIcone; selo: string; seloIcone: NomeIcone }[] = [
  {
    titulo: 'O salário acaba antes do mês?',
    texto: 'Você não está sozinho: boa parte dos brasileiros fecha o mês no vermelho ou com dívidas. O PragFy foi feito para essa realidade.',
    icone: 'wallet-outline',
    selo: 'Fechou o mês no vermelho?',
    seloIcone: 'alert-circle-outline',
  },
  {
    titulo: 'Conecte seus bancos com o Open Finance',
    texto: 'Seus gastos e receitas entram sozinhos e já categorizados. O que o PragFy não reconhecer, ele pergunta para você.',
    icone: 'business-outline',
    selo: 'Sincronizado via Open Finance',
    seloIcone: 'sync-outline',
  },
  {
    titulo: 'Um plano para a sua fase',
    texto: 'Sair das dívidas, criar um colchão ou investir: o PragFy entende a sua situação, mostra onde dá para economizar e monta o próximo passo.',
    icone: 'trail-sign-outline',
    selo: 'Fase 1 · Sair do vermelho',
    seloIcone: 'help-buoy-outline',
  },
];

export default function Onboarding() {
  const cores = useCores();
  const [i, setI] = useState(0);
  const ultimo = i === SLIDES.length - 1;
  const slide = SLIDES[i];

  return (
    <Tela
      rodape={
        <Botao titulo={ultimo ? 'Começar o diagnóstico  →' : 'Próximo  →'} onPress={() => (ultimo ? router.replace('/diagnostico') : setI(i + 1))} />
      }>
      <View style={{ alignItems: 'flex-end', minHeight: 24 }}>
        {!ultimo ? (
          <Pressable accessibilityRole="button" onPress={() => router.replace('/diagnostico')} hitSlop={10}>
            <Text style={[fonte('500'), { color: cores.apagado, fontSize: 15 }]}>Pular</Text>
          </Pressable>
        ) : null}
      </View>

      <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center', paddingVertical: 24 }}>
        <View
          style={{
            width: 240,
            height: 240,
            borderRadius: 120,
            alignItems: 'center',
            justifyContent: 'center',
            borderWidth: 1,
            borderColor: cores.borda,
            backgroundColor: cores.cartao,
            backgroundImage: 'linear-gradient(160deg, rgba(51, 85, 255, 0.28) 0%, rgba(22, 19, 60, 0.4) 100%)',
          }}>
          <Icone nome={slide.icone} cor="#9fb0ff" tamanho={96} />
        </View>
        <View
          style={{
            flexDirection: 'row',
            alignItems: 'center',
            gap: 8,
            marginTop: -24,
            paddingVertical: 9,
            paddingHorizontal: 14,
            borderRadius: 999,
            backgroundColor: cores.elevado,
            borderWidth: 1,
            borderColor: cores.borda,
            boxShadow: cores.sombra,
          }}>
          <Icone nome={slide.seloIcone} cor={cores.link} tamanho={16} />
          <Text style={[fonte('600'), { color: cores.texto, fontSize: 14 }]}>{slide.selo}</Text>
        </View>
      </View>

      <View style={{ gap: 14, paddingBottom: 8 }}>
        <View style={{ flexDirection: 'row', gap: 6 }}>
          {SLIDES.map((_, n) => (
            <View key={n} style={{ width: n === i ? 24 : 8, height: 8, borderRadius: 4, backgroundColor: n === i ? cores.destaque : cores.elevado }} />
          ))}
        </View>
        <Text style={[fonte('800'), { fontSize: 30, letterSpacing: -0.6, lineHeight: 36, color: cores.texto }]}>{slide.titulo}</Text>
        <Text style={[fonte(), { fontSize: 16, lineHeight: 24, color: cores.texto2 }]}>{slide.texto}</Text>
      </View>
    </Tela>
  );
}
