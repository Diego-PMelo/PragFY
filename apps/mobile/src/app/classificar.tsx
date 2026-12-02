import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useEffect, useRef, useState } from 'react';
import { Pressable, Switch, Text, View } from 'react-native';

import { api, detalheDoProblema, errosDeValidacao, type CategoriaInfo, type Transacao } from '@/api/client';
import { recarregarDadosBancarios, useCategorias, useConfig, usePendentes } from '@/api/consultas';
import { Aviso, Botao, Carregando, Cartao, Chips, Pergunta, Tela, Texto, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { diaMes } from '@/util/datas';
import { formatarReais } from '@/util/dinheiro';

/** "A classificar": toda transação precisa de categoria; o que o PragFy não reconheceu vem para cá. */
export default function Classificar() {
  const pendentes = usePendentes();
  const catalogo = useCategorias();
  const config = useConfig();
  const qc = useQueryClient();
  const [aviso, setAviso] = useState<string | null>(null);
  const pediuSugestoes = useRef(false);

  // Pendentes que ainda não têm sugestão: pede à IA uma vez ao abrir a tela
  const semSugestao = pendentes.data?.some((t) => !t.sugestaoCategoriaId) ?? false;
  useEffect(() => {
    if (!config.data?.iaConfigurada || !semSugestao || pediuSugestoes.current) return;
    pediuSugestoes.current = true;
    api.POST('/api/transacoes/pendentes/sugerir').then(() => qc.invalidateQueries({ queryKey: ['pendentes'] }));
  }, [config.data?.iaConfigurada, semSugestao, qc]);

  if (pendentes.isPending || catalogo.isPending) return <Carregando />;

  return (
    <Tela rodape={<Botao titulo="Voltar" tipo="secundario" onPress={() => router.back()} />}>
      <Titulo sub="Movimentações que o PragFy não reconheceu. Diga o que são para a análise ficar certa.">A classificar</Titulo>
      {aviso ? <Aviso tipo="info">{aviso}</Aviso> : null}
      {pendentes.data?.length === 0 ? <Aviso tipo="info">Pronto! Tudo classificado.</Aviso> : null}
      {pendentes.data?.map((t) => (
        <ItemPendente
          key={t.id}
          transacao={t}
          catalogo={catalogo.data!}
          aoClassificar={async (outras) => {
            setAviso(outras > 0 ? `Classificada, e mais ${outras} com a mesma descrição.` : 'Classificada.');
            await recarregarDadosBancarios(qc);
          }}
        />
      ))}
    </Tela>
  );
}

function ItemPendente({
  transacao: t,
  catalogo,
  aoClassificar,
}: {
  transacao: Transacao;
  catalogo: NonNullable<ReturnType<typeof useCategorias>['data']>;
  aoClassificar: (outras: number) => Promise<void>;
}) {
  const cores = useCores();
  const [aberto, setAberto] = useState(false);
  const [lembrar, setLembrar] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const entrada = t.direcao === 'Entrada';

  // Entrada: receitas ou transferências. Saída: despesas (por grupo) ou transferências.
  const secoes: { titulo: string; categorias: CategoriaInfo[] }[] = entrada
    ? [{ titulo: 'Receita', categorias: catalogo.receitas }]
    : catalogo.grupos.map((g) => ({ titulo: g.nome, categorias: g.categorias }));
  secoes.push({ titulo: 'Só mudou de lugar (não é receita nem gasto)', categorias: catalogo.transferencias });

  const nomeDaCategoria = (id: string) =>
    [...catalogo.receitas, ...catalogo.transferencias, ...catalogo.grupos.flatMap((g) => g.categorias)].find((c) => c.id === id)?.nome ?? id;

  const escolher = async (categoriaId: string) => {
    setErro(null);
    const { data, error, response } = await api.PUT('/api/transacoes/{id}/categoria', {
      params: { path: { id: t.id } },
      body: { categoriaId, lembrar },
    });
    if (!response.ok || !data) {
      setErro(Object.values(errosDeValidacao(error)).flat()[0] ?? detalheDoProblema(error) ?? `Erro ${response.status}`);
      return;
    }
    await aoClassificar(Number(data.outrasClassificadas));
  };

  return (
    <Cartao cor={cores.ambar}>
      <Pressable accessibilityRole="button" onPress={() => setAberto(!aberto)} style={{ gap: 4 }}>
        <View style={{ flexDirection: 'row', justifyContent: 'space-between', gap: 10 }}>
          <Text style={{ color: cores.texto, fontSize: 15, fontWeight: '600', flexShrink: 1 }}>{t.descricao}</Text>
          <Text style={{ color: entrada ? cores.verde : cores.texto, fontWeight: '700' }}>
            {entrada ? '+' : '−'} {formatarReais(t.valor)}
          </Text>
        </View>
        <Texto fraco>
          {diaMes(t.data)} · {t.conta}
          {t.categoriaAgregador ? ` · banco diz: ${t.categoriaAgregador}` : ''}
        </Texto>
        {!aberto ? <Text style={{ color: cores.destaque, fontWeight: '700' }}>{entrada ? 'O que é essa entrada?' : 'O que foi esse gasto?'}</Text> : null}
      </Pressable>

      {t.sugestaoCategoriaId && !aberto ? (
        <View style={{ gap: 6 }}>
          <Texto fraco>
            ✦ A IA acha que é {nomeDaCategoria(t.sugestaoCategoriaId)}. {t.sugestaoPorque}
          </Texto>
          <Botao titulo={`Sim, é ${nomeDaCategoria(t.sugestaoCategoriaId)}`} onPress={() => escolher(t.sugestaoCategoriaId!)} />
        </View>
      ) : null}

      {aberto ? (
        <>
          {secoes.map((s) => (
            <View key={s.titulo} style={{ gap: 6 }}>
              <Pergunta>{s.titulo}</Pergunta>
              <Chips opcoes={s.categorias.map((c) => ({ id: c.id, rotulo: c.nome }))} valor="" onChange={escolher} />
            </View>
          ))}
          <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', marginTop: 8 }}>
            <Texto fraco>Lembrar para as próximas com esta descrição</Texto>
            <Switch value={lembrar} onValueChange={setLembrar} />
          </View>
          {erro ? <Aviso>{erro}</Aviso> : null}
        </>
      ) : null}
    </Cartao>
  );
}
