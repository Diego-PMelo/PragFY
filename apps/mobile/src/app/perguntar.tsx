import { router, useLocalSearchParams } from 'expo-router';
import { useState } from 'react';
import { Pressable, Text } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao } from '@/api/client';
import { useConfig } from '@/api/consultas';
import { AvisoIaDesligada, SeloIA } from '@/componentes/ia';
import { Aviso, Botao, Campo, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';

const SUGESTOES = [
  'O que é o rotativo do cartão e por que ele é tão caro?',
  'Vale a pena usar o 13º para quitar dívida?',
  'O que é CET e por que perguntar no banco?',
  'Onde costuma ficar a reserva de emergência?',
  'Qual a diferença entre renda fixa e ações?',
];

/** Pergunte à IA: dúvidas sobre dinheiro, em linguagem simples, sem indicação de produtos. */
export default function Perguntar() {
  const cores = useCores();
  const config = useConfig();
  const { sobre } = useLocalSearchParams<{ sobre?: string }>();
  const [pergunta, setPergunta] = useState('');
  const [resposta, setResposta] = useState<{ pergunta: string; texto: string } | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [pensando, setPensando] = useState(false);

  const enviar = async (texto: string) => {
    if (!texto.trim()) return;
    setErro(null);
    setPensando(true);
    const { data, error, response } = await api.POST('/api/ia/perguntar', { body: { pergunta: texto.trim(), sobre: sobre ?? null } });
    setPensando(false);
    if (!response.ok || !data) {
      setErro(Object.values(errosDeValidacao(error)).flat()[0] ?? detalheDoProblema(error) ?? `Não foi possível responder (${response.status}).`);
      return;
    }
    setResposta({ pergunta: texto.trim(), texto: data.resposta });
    setPergunta('');
  };

  return (
    <Tela rodape={<Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />}>
      <SeloIA texto="Pergunte à IA" />
      <Titulo sub={sobre ? `Sobre: ${sobre}` : 'Dúvidas sobre dinheiro, em linguagem simples. O PragFy não indica produtos.'}>Pergunte à IA</Titulo>
      <AvisoIaDesligada />

      {resposta ? (
        <Cartao cor={cores.destaque}>
          <Text style={{ color: cores.texto, fontWeight: '700' }}>{resposta.pergunta}</Text>
          <Texto>{resposta.texto}</Texto>
        </Cartao>
      ) : null}
      {pensando ? <Texto fraco>Pensando…</Texto> : null}
      {erro ? <Aviso>{erro}</Aviso> : null}

      <Campo
        rotulo="Sua pergunta"
        placeholder="Ex.: vale a pena parcelar a fatura?"
        multiline
        maxLength={500}
        value={pergunta}
        onChangeText={setPergunta}
      />
      <Botao titulo="Perguntar" carregando={pensando} desativado={!config.data?.iaConfigurada || !pergunta.trim()} onPress={() => enviar(pergunta)} />

      <Texto fraco>Ou toque numa pergunta:</Texto>
      {SUGESTOES.map((s) => (
        <Pressable key={s} accessibilityRole="button" disabled={pensando || !config.data?.iaConfigurada} onPress={() => enviar(s)}>
          <Cartao>
            <Text style={{ color: cores.destaque, fontWeight: '600' }}>{s}</Text>
          </Cartao>
        </Pressable>
      ))}
    </Tela>
  );
}
