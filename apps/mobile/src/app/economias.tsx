import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Switch, Text, View } from 'react-native';

import { api, detalheDoProblema } from '@/api/client';
import { useCategorias, useConfig, useEconomias } from '@/api/consultas';
import { AvisoIaDesligada, SeloIA } from '@/componentes/ia';
import { Aviso, Botao, Carregando, Cartao, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { formatarReais } from '@/util/dinheiro';

const DIFICULDADE = { Facil: 'Fácil', Medio: 'Médio', Dificil: 'Difícil' } as Record<string, string>;

/** Onde dá para economizar: a IA sugere, o código confere e o usuário escolhe o que tentar. */
export default function EconomiasTela() {
  const cores = useCores();
  const qc = useQueryClient();
  const config = useConfig();
  const economias = useEconomias();
  const { indice } = useCategorias();
  const [gerando, setGerando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  if (economias.isPending) return <Carregando />;
  const e = economias.data;

  const recarregar = () => Promise.all([qc.invalidateQueries({ queryKey: ['economias'] }), qc.invalidateQueries({ queryKey: ['plano'] })]);

  const gerar = async () => {
    setErro(null);
    setGerando(true);
    const { error, response } = await api.POST('/api/ia/economias');
    setGerando(false);
    if (!response.ok) setErro(detalheDoProblema(error) ?? `Não foi possível sugerir (${response.status}).`);
    await recarregar();
  };

  const escolher = async (id: string, escolhida: boolean) => {
    await api.PUT('/api/ia/economias/{id}', { params: { path: { id } }, body: { escolhida } });
    await recarregar();
  };

  return (
    <Tela
      rodape={
        <>
          {config.data?.iaConfigurada ? (
            <Botao titulo={e?.sugestoes.length ? 'Pedir novas sugestões' : 'Pedir sugestões à IA'} tipo={e?.sugestoes.length ? 'secundario' : 'principal'} carregando={gerando} onPress={gerar} />
          ) : null}
          <Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />
        </>
      }>
      <SeloIA />
      <Titulo sub="Sem mexer no essencial. Marque o que você quer tentar: o valor entra no seu plano.">Onde dá para economizar</Titulo>
      <AvisoIaDesligada />
      {erro ? <Aviso>{erro}</Aviso> : null}
      {gerando ? <Texto fraco>A IA está olhando seus gastos dos últimos meses…</Texto> : null}

      {e && e.sugestoes.length > 0 ? (
        <Cartao cor={cores.verde}>
          <Texto fraco>Você escolheu economizar</Texto>
          <Text style={{ color: cores.texto, fontSize: 26, fontWeight: '800' }}>{formatarReais(e.totalEscolhido)} por mês</Text>
        </Cartao>
      ) : null}

      {e?.sugestoes.map((s) => {
        const categoria = indice.get(s.categoriaId);
        return (
          <Cartao key={s.id} cor={categoria?.cor}>
            <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
              <Text style={{ color: cores.texto, fontWeight: '700', flexShrink: 1 }}>{s.titulo}</Text>
              <Switch value={s.escolhida} onValueChange={(v) => escolher(s.id, v)} />
            </View>
            <Texto fraco>{s.detalhe}</Texto>
            <Texto fraco>
              {categoria?.nome ?? s.categoriaId}: {formatarReais(s.valorAtual)} por mês → {formatarReais(Number(s.valorAtual) - Number(s.economiaMensal))} · economia de{' '}
              {formatarReais(s.economiaMensal)} · {DIFICULDADE[s.dificuldade] ?? s.dificuldade}
            </Texto>
            {s.categoriaId === 'apostas' ? (
              <Texto fraco>
                Se for difícil parar sozinho: as plataformas autorizadas oferecem autoexclusão, e o SUS tem atendimento gratuito nos CAPS.
              </Texto>
            ) : null}
          </Cartao>
        );
      })}

      {e && e.sugestoes.length === 0 && !gerando && config.data?.iaConfigurada ? (
        <Texto fraco>Ainda sem sugestões. A IA precisa dos gastos de pelo menos um mês completo das contas conectadas.</Texto>
      ) : null}
    </Tela>
  );
}
