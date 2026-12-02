import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Text } from 'react-native';

import { api, detalheDoProblema } from '@/api/client';
import { useIA, useLeitura } from '@/api/consultas';
import { AvisoIaDesligada, SeloIA } from '@/componentes/ia';
import { Cabecalho } from '@/componentes/blocos';
import { Aviso, Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { dataHora } from '@/util/datas';

/** Leitura do diagnóstico pela IA: o que os números e as palavras da pessoa dizem. */
export default function LeituraTela() {
  const cores = useCores();
  const qc = useQueryClient();
  const iaEstado = useIA();
  const leitura = useLeitura();
  const [gerando, setGerando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  if (leitura.isPending || iaEstado.carregando) return <Carregando />;

  const gerar = async () => {
    setErro(null);
    setGerando(true);
    const { error, response } = await api.POST('/api/ia/leitura');
    setGerando(false);
    if (!response.ok) setErro(detalheDoProblema(error) ?? `Não foi possível fazer a leitura (${response.status}).`);
    await qc.invalidateQueries({ queryKey: ['leitura'] });
  };

  const l = leitura.data;
  const ia = iaEstado.ligada;

  return (
    <Tela
      rodape={
        <>
          {ia ? <Botao titulo={l ? 'Refazer a leitura' : 'Fazer a leitura'} tipo={l ? 'secundario' : 'principal'} carregando={gerando} onPress={gerar} /> : null}
          <Botao titulo="Ver meu plano" tipo={l ? 'principal' : 'secundario'} onPress={() => router.replace('/plano')} />
          <Botao titulo="Ir para o início" tipo="secundario" onPress={() => router.replace('/inicio')} />
        </>
      }>
      <Cabecalho voltar titulo="Leitura da IA" direita={<SeloIA />} />
      <AvisoIaDesligada />
      {erro ? <Aviso>{erro}</Aviso> : null}

      {gerando ? <Texto fraco>A IA está lendo seus números e o que você escreveu…</Texto> : null}

      {l ? (
        <>
          <Titulo sub={`Feita em ${dataHora(l.geradaEm)}`}>{l.titulo}</Titulo>
          <Cartao>
            <Texto>{l.resumo}</Texto>
          </Cartao>
          {l.pontosDeAtencao.length ? (
            <Cartao cor={cores.vermelho}>
              <Text style={{ ...fonte(), color: cores.texto, ...fonte('700') }}>Pontos de atenção</Text>
              {l.pontosDeAtencao.map((p) => (
                <Texto key={p}>• {p}</Texto>
              ))}
            </Cartao>
          ) : null}
          {l.oQueEstaBom.length ? (
            <Cartao cor={cores.verde}>
              <Text style={{ ...fonte(), color: cores.texto, ...fonte('700') }}>O que já está bom</Text>
              {l.oQueEstaBom.map((p) => (
                <Texto key={p}>• {p}</Texto>
              ))}
            </Cartao>
          ) : null}
          <Cartao cor={cores.destaque}>
            <Text style={{ ...fonte(), color: cores.texto, ...fonte('700') }}>Primeiro passo</Text>
            <Texto>{l.primeiroPasso}</Texto>
          </Cartao>
        </>
      ) : !gerando && ia ? (
        <Titulo sub="A IA lê suas respostas e o que você escreveu, explica sua fase e sugere o primeiro passo.">Leitura do seu diagnóstico</Titulo>
      ) : null}
    </Tela>
  );
}
