import { zodResolver } from '@hookform/resolvers/zod';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useEffect, useState } from 'react';
import { Controller, useForm, type Path } from 'react-hook-form';
import { Text } from 'react-native';
import { z } from 'zod';

import { api, errosDeValidacao, type Diagnostico, type OpcoesDiagnostico } from '@/api/client';
import { chaves, useDiagnostico, useOpcoesDiagnostico } from '@/api/consultas';
import { Aviso, Botao, Campo, Carregando, Chips, ListaOpcoes, Pergunta, Progresso, Tela, Titulo } from '@/componentes/ui';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';
import { lerReais, paraCampo } from '@/util/dinheiro';

const escolha = z.string().min(1, 'Escolha uma opção.');
const valor = z.string().refine((v) => {
  const n = lerReais(v);
  return n === null || (!Number.isNaN(n) && n <= 10_000_000);
}, 'Informe um valor como 2.350,00 ou deixe em branco.');

const esquema = z.object({
  rendaMensal: valor,
  vinculo: escolha,
  dependentes: escolha,
  custoDeVidaMensal: valor,
  gastoGrande: escolha,
  outraDivida: escolha,
  reservaAtual: valor,
  investe: escolha,
  objetivos: z.array(z.string()).min(1, 'Escolha ao menos um objetivo.'),
  reacaoQueda: escolha,
  experiencia: escolha,
  textoLivre: z.string().max(500, 'Use no máximo 500 caracteres.'),
});
type Form = z.infer<typeof esquema>;

/** As 7 etapas do protótipo, com os campos de cada uma. */
const ETAPAS: { titulo: string; campos: Path<Form>[] }[] = [
  { titulo: 'Quanto entra por mês?', campos: ['rendaMensal', 'vinculo', 'dependentes'] },
  { titulo: 'Qual é o seu custo de vida?', campos: ['custoDeVidaMensal', 'gastoGrande'] },
  { titulo: 'Você tem dívidas?', campos: ['outraDivida'] },
  { titulo: 'O que você já tem guardado?', campos: ['reservaAtual', 'investe'] },
  { titulo: 'O que você quer conquistar?', campos: ['objetivos'] },
  { titulo: 'Como você lida com risco?', campos: ['reacaoQueda', 'experiencia'] },
  { titulo: 'Agora, com as suas palavras', campos: ['textoLivre'] },
];

function valoresIniciais(d: Diagnostico | null | undefined): Form {
  return {
    rendaMensal: paraCampo(d?.rendaMensal),
    vinculo: d?.vinculo ?? '',
    dependentes: d?.dependentes ?? '',
    custoDeVidaMensal: paraCampo(d?.custoDeVidaMensal),
    gastoGrande: d?.gastoGrande ?? '',
    outraDivida: d?.outraDivida ?? '',
    reservaAtual: paraCampo(d?.reservaAtual),
    investe: d?.investe ?? '',
    objetivos: d?.objetivos ?? [],
    reacaoQueda: d?.reacaoQueda ?? '',
    experiencia: d?.experiencia ?? '',
    textoLivre: d?.textoLivre ?? '',
  };
}

export default function DiagnosticoTela() {
  const opcoes = useOpcoesDiagnostico();
  const atual = useDiagnostico();

  if (opcoes.isPending || atual.isPending) return <Carregando />;
  if (opcoes.isError) return <Tela><Aviso>Não foi possível carregar as perguntas: {opcoes.error.message}</Aviso></Tela>;

  return <Questionario opcoes={opcoes.data} atual={atual.data ?? null} />;
}

function Questionario({ opcoes, atual }: { opcoes: OpcoesDiagnostico; atual: Diagnostico | null }) {
  const cores = useCores();
  const queryClient = useQueryClient();
  const [etapa, setEtapa] = useState(0);
  const [erro, setErro] = useState<string | null>(null);
  const { control, handleSubmit, trigger, setError, clearErrors, formState, reset } = useForm<Form>({
    resolver: zodResolver(esquema),
    defaultValues: valoresIniciais(atual),
  });

  useEffect(() => reset(valoresIniciais(atual)), [atual, reset]);

  const ultima = etapa === ETAPAS.length - 1;

  const enviar = handleSubmit(async (f) => {
    setErro(null);
    const { response, error } = await api.PUT('/api/diagnostico', {
      body: {
        ...f,
        rendaMensal: lerReais(f.rendaMensal),
        custoDeVidaMensal: lerReais(f.custoDeVidaMensal),
        reservaAtual: lerReais(f.reservaAtual),
        textoLivre: f.textoLivre.trim() || null,
      },
    });
    if (!response.ok) {
      const erros = errosDeValidacao(error);
      Object.entries(erros).forEach(([campo, msgs]) => setError(campo as Path<Form>, { message: msgs.join(' ') }));
      setErro(`Revise as respostas (${response.status}).`);
      return;
    }
    await queryClient.invalidateQueries({ queryKey: chaves.diagnostico });
    await queryClient.invalidateQueries({ queryKey: ['plano'] });
    router.replace('/leitura');
  });

  const avancar = async () => {
    if (!(await trigger(ETAPAS[etapa].campos))) return;
    if (ultima) await enviar();
    else setEtapa(etapa + 1);
  };

  const campoValor = (nome: 'rendaMensal' | 'custoDeVidaMensal' | 'reservaAtual', rotulo: string) => (
    <Controller
      control={control}
      name={nome}
      render={({ field }) => (
        <Campo
          rotulo={rotulo}
          placeholder="R$ 0,00 (opcional)"
          keyboardType="decimal-pad"
          value={field.value}
          onChangeText={(v) => {
            field.onChange(v);
            clearErrors(nome);
          }}
          onBlur={field.onBlur}
          erro={formState.errors[nome]?.message}
        />
      )}
    />
  );

  const chips = (nome: Path<Form>, lista: OpcoesDiagnostico['vinculo']) => (
    <Controller
      control={control}
      name={nome}
      render={({ field }) => (
        <>
          <Chips
            opcoes={lista}
            valor={field.value as string}
            onChange={(v) => {
              field.onChange(v);
              clearErrors(nome);
            }}
          />
          {formState.errors[nome as keyof Form]?.message ? (
            <Text style={{ ...fonte(), color: cores.vermelho, fontSize: 13 }}>{formState.errors[nome as keyof Form]?.message}</Text>
          ) : null}
        </>
      )}
    />
  );

  const lista = (nome: 'outraDivida' | 'reacaoQueda', itens: OpcoesDiagnostico['vinculo']) => (
    <Controller
      control={control}
      name={nome}
      render={({ field }) => (
        <>
          <ListaOpcoes
            opcoes={itens}
            valor={field.value}
            onChange={(v) => {
              field.onChange(v);
              clearErrors(nome);
            }}
          />
          {formState.errors[nome]?.message ? <Text style={{ ...fonte(), color: cores.vermelho, fontSize: 13 }}>{formState.errors[nome]?.message}</Text> : null}
        </>
      )}
    />
  );

  return (
    <Tela
      rodape={
        <>
          <Botao titulo={ultima ? 'Salvar meu diagnóstico' : 'Continuar'} onPress={avancar} carregando={formState.isSubmitting} />
          {etapa > 0 ? <Botao titulo="Voltar" tipo="secundario" onPress={() => setEtapa(etapa - 1)} /> : null}
        </>
      }>
      <Progresso atual={etapa + 1} total={ETAPAS.length} />
      <Titulo>{ETAPAS[etapa].titulo}</Titulo>

      {etapa === 0 && (
        <>
          {campoValor('rendaMensal', 'Renda mensal (somando salário, bicos e benefícios)')}
          <Pergunta>Sua renda principal vem de</Pergunta>
          {chips('vinculo', opcoes.vinculo)}
          <Pergunta>Pessoas que dependem de você</Pergunta>
          {chips('dependentes', opcoes.dependentes)}
        </>
      )}
      {etapa === 1 && (
        <>
          {campoValor('custoDeVidaMensal', 'Custo de vida por mês (contas, mercado, transporte, parcelas)')}
          <Pergunta>Algum gasto grande previsto nos próximos 12 meses?</Pergunta>
          {chips('gastoGrande', opcoes.gastoGrande)}
        </>
      )}
      {etapa === 2 && (
        <>
          <Text style={{ ...fonte(), color: cores.texto2, fontSize: 14 }}>
            As dívidas do banco (cartão, cheque especial, empréstimos) vão entrar sozinhas pelo Open Finance. Aqui, conte as que o banco não mostra.
          </Text>
          <Pergunta>Além das do banco, você tem outra dívida?</Pergunta>
          {lista('outraDivida', opcoes.outraDivida)}
        </>
      )}
      {etapa === 3 && (
        <>
          {campoValor('reservaAtual', 'Quanto você tem guardado hoje')}
          <Pergunta>Você investe em alguma coisa?</Pergunta>
          {chips('investe', opcoes.investe)}
        </>
      )}
      {etapa === 4 && (
        <Controller
          control={control}
          name="objetivos"
          render={({ field }) => (
            <>
              <Text style={{ ...fonte(), color: cores.texto2, fontSize: 14 }}>Escolha quantos quiser. O prazo de cada objetivo muda o plano.</Text>
              <Chips
                opcoes={opcoes.objetivos}
                valor={field.value}
                onChange={(id) => {
                  field.onChange(field.value.includes(id) ? field.value.filter((o) => o !== id) : [...field.value, id]);
                  clearErrors('objetivos');
                }}
              />
              {formState.errors.objetivos?.message ? (
                <Text style={{ ...fonte(), color: cores.vermelho, fontSize: 13 }}>{formState.errors.objetivos.message}</Text>
              ) : null}
            </>
          )}
        />
      )}
      {etapa === 5 && (
        <>
          <Pergunta>Se um dinheiro guardado caísse 20% em um mês, você:</Pergunta>
          {lista('reacaoQueda', opcoes.reacaoQueda)}
          <Pergunta>Já investiu em algo que oscila, como ações ou FIIs?</Pergunta>
          {chips('experiencia', opcoes.experiencia)}
        </>
      )}
      {etapa === 6 && (
        <Controller
          control={control}
          name="textoLivre"
          render={({ field }) => (
            <>
              <Text style={{ ...fonte(), color: cores.texto2, fontSize: 14 }}>
                Conte seus planos, dificuldades e medos. A IA usa isso para entender o que os números não mostram. Fica guardado criptografado.
              </Text>
              <Campo
                rotulo={`Seu texto (${field.value.length}/${opcoes.tamanhoMaximoTextoLivre})`}
                multiline
                maxLength={Number(opcoes.tamanhoMaximoTextoLivre)}
                placeholder='Ex.: "minha renda varia", "pago só o mínimo do cartão", "tenho medo de investir".'
                value={field.value}
                onChangeText={field.onChange}
                onBlur={field.onBlur}
                erro={formState.errors.textoLivre?.message}
              />
            </>
          )}
        />
      )}

      {erro ? <Aviso>{erro}</Aviso> : null}
    </Tela>
  );
}
