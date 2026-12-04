/**
 * Blocos visuais do protótipo (prototipo/prints): cartão de destaque com degradê, itens com ícone e seta,
 * indicador de fase, saudação com o sino e aviso de pendência.
 */
import { router } from 'expo-router';
import type { ReactNode } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

import { Icone, type NomeIcone } from '@/componentes/icone';
import { BrilhoDoDegrade, Degrades, RAIO, useCores, type Paleta } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

export type Tom = 'vermelho' | 'ambar' | 'verde' | 'violeta' | 'azul';

/** Fundo, cor do ícone e borda de cada tom. */
export function corDoTom(c: Paleta, tom: Tom) {
  return {
    vermelho: { fundo: c.vermelhoSuave, cor: c.vermelho, borda: c.vermelhoBorda },
    ambar: { fundo: c.ambarSuave, cor: c.ambar, borda: c.ambarBorda },
    verde: { fundo: c.verdeSuave, cor: c.verde, borda: c.verdeBorda },
    violeta: { fundo: c.violetaSuave, cor: c.violetaTexto, borda: c.violetaBorda },
    azul: { fundo: c.destaqueSuave, cor: c.link, borda: c.azulBorda },
  }[tom];
}

/** Ícone num quadrado de cantos arredondados, na cor do tom. */
export function QuadradoIcone({ icone, tom, tamanho = 44 }: { icone: NomeIcone; tom: Tom; tamanho?: number }) {
  const t = corDoTom(useCores(), tom);
  return (
    <View style={{ width: tamanho, height: tamanho, borderRadius: 13, backgroundColor: t.fundo, alignItems: 'center', justifyContent: 'center' }}>
      <Icone nome={icone} cor={t.cor} tamanho={Math.round(tamanho * 0.48)} />
    </View>
  );
}

const fundoDoDegrade: Record<keyof typeof Degrades, string> = {
  azul: '#1e1870',
  vermelho: '#6e1a3c',
  verde: '#134e4a',
  violeta: '#1e1870',
  avatar: '#3355ff',
  ia: 'transparent',
};

type Bloco = { icone: NomeIcone; rotulo: string; valor: string };

/** O cartão grande do topo: rótulo, valor em destaque, uma nota e até dois blocos (ex.: Entrou / Saiu). */
export function CartaoDestaque({
  rotulo,
  valor,
  nota,
  blocos,
  degrade = 'azul',
  canto,
  children,
  onPress,
}: {
  rotulo: string;
  valor: string;
  nota?: string;
  blocos?: Bloco[];
  degrade?: 'azul' | 'vermelho' | 'verde' | 'violeta';
  canto?: ReactNode;
  children?: ReactNode;
  onPress?: () => void;
}) {
  const conteudo = (
    <View
      style={[
        s.destaque,
        { backgroundColor: fundoDoDegrade[degrade], backgroundImage: Degrades[degrade], boxShadow: BrilhoDoDegrade[degrade] },
      ]}>
      <View style={s.bolha} />
      <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' }}>
        <Text style={[s.branco, { fontSize: 14, opacity: 0.85 }]}>{rotulo}</Text>
        {canto}
      </View>
      <Text style={[s.branco, fonte('800'), { fontSize: 32, letterSpacing: -0.6, marginTop: 4 }]} adjustsFontSizeToFit numberOfLines={1}>
        {valor}
      </Text>
      {nota ? <Text style={[s.branco, { fontSize: 13, opacity: 0.9, lineHeight: 18 }]}>{nota}</Text> : null}
      {blocos?.length ? (
        <View style={{ flexDirection: 'row', gap: 10, marginTop: 8 }}>
          {blocos.map((b) => (
            <View key={b.rotulo} style={s.mini}>
              <View style={{ flexDirection: 'row', alignItems: 'center', gap: 5 }}>
                <Icone nome={b.icone} cor="rgba(255,255,255,0.85)" tamanho={13} />
                <Text style={[s.branco, { fontSize: 12, opacity: 0.85 }]}>{b.rotulo}</Text>
              </View>
              <Text style={[s.branco, fonte('700'), { fontSize: 16, marginTop: 3 }]} numberOfLines={1} adjustsFontSizeToFit>
                {b.valor}
              </Text>
            </View>
          ))}
        </View>
      ) : null}
      {children}
    </View>
  );
  return onPress ? (
    <Pressable accessibilityRole="button" onPress={onPress} style={({ pressed }) => (pressed ? { opacity: 0.9 } : null)}>
      {conteudo}
    </Pressable>
  ) : (
    conteudo
  );
}

/** Cartão com ícone colorido, título, texto e seta (ex.: "R$ 454 de juros…", "A IA encontrou…"). */
export function ItemAcao({
  icone,
  tom,
  titulo,
  texto,
  onPress,
  ia,
}: {
  icone: NomeIcone;
  tom: Tom;
  titulo: string;
  texto?: string;
  onPress?: () => void;
  /** Destaca como sugestão da IA (fundo violeta). */
  ia?: boolean;
}) {
  const c = useCores();
  return (
    <Pressable
      accessibilityRole={onPress ? 'button' : undefined}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [
        s.item,
        { backgroundColor: c.cartao, borderColor: c.borda, boxShadow: c.sombra },
        ia ? { backgroundImage: Degrades.ia, borderColor: c.violetaBorda } : null,
        pressed ? { opacity: 0.85 } : null,
      ]}>
      <QuadradoIcone icone={icone} tom={tom} />
      <View style={{ flex: 1, gap: 3 }}>
        <Text style={[fonte('700'), { fontSize: 15, color: c.texto, lineHeight: 20 }]}>{titulo}</Text>
        {texto ? <Text style={[fonte(), { fontSize: 13, color: c.apagado, lineHeight: 18 }]}>{texto}</Text> : null}
      </View>
      {onPress ? <Icone nome="chevron-forward" cor={c.texto2} tamanho={18} /> : null}
    </Pressable>
  );
}

const FASES = [
  { nome: 'Sair do vermelho', icone: 'help-buoy-outline', tom: 'vermelho' },
  { nome: 'Criar um colchão', icone: 'umbrella-outline', tom: 'ambar' },
  { nome: 'Fazer o dinheiro crescer', icone: 'trending-up', tom: 'verde' },
] as const;

/** Fase do plano (1, 2 ou 3) com os passos ①②③, a barra de progresso, o porquê da fase (no Plano) e o próximo passo. */
export function IndicadorFase({
  fase,
  progresso,
  motivo,
  proximoPasso,
  onPress,
}: {
  fase: 1 | 2 | 3;
  /** De 0 a 1, quanto da fase já foi feito. */
  progresso: number;
  motivo?: string;
  proximoPasso?: string;
  onPress?: () => void;
}) {
  const c = useCores();
  const f = FASES[fase - 1];
  const t = corDoTom(c, f.tom);
  return (
    <Pressable
      accessibilityRole={onPress ? 'button' : undefined}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [s.item, s.coluna, { backgroundColor: c.cartao, borderColor: c.borda, boxShadow: c.sombra }, pressed ? { opacity: 0.85 } : null]}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12 }}>
        <QuadradoIcone icone={f.icone} tom={f.tom} />
        <View style={{ flex: 1 }}>
          <Text style={[fonte(), { fontSize: 13, color: c.apagado }]}>Fase {fase} de 3</Text>
          <Text style={[fonte('700'), { fontSize: 16, color: c.texto }]}>{f.nome}</Text>
        </View>
        <View style={{ flexDirection: 'row', alignItems: 'center' }}>
          {[1, 2, 3].map((n) => (
            <View key={n} style={{ flexDirection: 'row', alignItems: 'center' }}>
              {n > 1 ? <View style={{ width: 8, height: 2, backgroundColor: c.borda }} /> : null}
              <View
                style={[
                  s.passo,
                  { backgroundColor: c.input },
                  n < fase ? { backgroundColor: c.verde } : null,
                  n === fase ? { backgroundColor: c.destaqueForte, boxShadow: '0px 0px 0px 3px rgba(51, 85, 255, 0.25)' } : null,
                ]}>
                {n < fase ? (
                  <Icone nome="checkmark" cor="#fff" tamanho={14} />
                ) : (
                  <Text style={[fonte('700'), { fontSize: 12, color: n === fase ? '#fff' : c.apagado }]}>{n}</Text>
                )}
              </View>
            </View>
          ))}
        </View>
      </View>
      <View style={{ height: 6, borderRadius: 3, backgroundColor: c.input, overflow: 'hidden' }}>
        <View style={{ height: 6, borderRadius: 3, backgroundColor: t.cor, width: `${Math.max(4, Math.min(100, progresso * 100))}%` }} />
      </View>
      {motivo ? <Text style={[fonte(), { fontSize: 13.5, color: c.texto2, lineHeight: 19 }]}>{motivo}</Text> : null}
      {proximoPasso ? (
        <View style={{ flexDirection: 'row', gap: 8, alignItems: 'flex-start', paddingTop: motivo ? 10 : 0, borderTopWidth: motivo ? 1 : 0, borderTopColor: c.borda }}>
          <Icone nome="arrow-forward-circle-outline" cor={t.cor} tamanho={17} />
          <Text style={[fonte(), { flex: 1, fontSize: 13, color: c.texto2, lineHeight: 18 }]}>
            <Text style={fonte('600')}>Próximo passo: </Text>
            {proximoPasso}
          </Text>
        </View>
      ) : null}
    </Pressable>
  );
}

/** Topo do Início: avatar com a inicial, "Olá, Nome" e o sino com o número de avisos não lidos. */
export function Saudacao({ nome, naoLidas, onSino }: { nome?: string | null; naoLidas: number; onSino?: () => void }) {
  const c = useCores();
  const primeiro = nome?.trim().split(/\s+/)[0];
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12, marginTop: 4 }}>
      <View style={[s.avatar, { backgroundImage: Degrades.avatar }]}>
        <Text style={[fonte('700'), { color: '#fff', fontSize: 18 }]}>{(primeiro?.[0] ?? '?').toUpperCase()}</Text>
      </View>
      <View style={{ flex: 1 }}>
        <Text style={[fonte(), { fontSize: 14, color: c.texto2 }]}>Olá,</Text>
        <Text style={[fonte('700'), { fontSize: 19, color: c.texto }]} numberOfLines={1}>
          {primeiro ?? 'tudo bem?'} 👋
        </Text>
      </View>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={naoLidas ? `${naoLidas} avisos não lidos` : 'Avisos'}
        onPress={onSino}
        style={[s.sino, { backgroundColor: c.cartao, borderColor: c.borda }]}>
        <Icone nome="notifications-outline" cor={c.texto2} tamanho={21} />
        {naoLidas > 0 ? (
          <View style={[s.contador, { backgroundColor: c.vermelho, borderColor: c.fundo }]}>
            <Text style={[fonte('700'), { color: '#fff', fontSize: 11 }]}>{naoLidas > 9 ? '9+' : naoLidas}</Text>
          </View>
        ) : null}
      </Pressable>
    </View>
  );
}

/** Aviso que pede uma ação (ex.: "Chegou R$ 150,00 de J SILVA — toque para classificar"). */
export function AvisoPendente({
  titulo,
  texto,
  onPress,
  tom = 'ambar',
  icone = 'help-circle-outline',
}: {
  titulo: string;
  texto?: string;
  onPress?: () => void;
  tom?: Tom;
  icone?: NomeIcone;
}) {
  const c = useCores();
  const t = corDoTom(c, tom);
  return (
    <Pressable
      accessibilityRole={onPress ? 'button' : undefined}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [s.item, { backgroundColor: t.fundo, borderColor: t.borda }, pressed ? { opacity: 0.85 } : null]}>
      <Icone nome={icone} cor={t.cor} tamanho={26} />
      <View style={{ flex: 1, gap: 2 }}>
        <Text style={[fonte('700'), { fontSize: 15, color: c.texto }]}>{titulo}</Text>
        {texto ? <Text style={[fonte(), { fontSize: 13, color: c.texto2, lineHeight: 18 }]}>{texto}</Text> : null}
      </View>
      {onPress ? <Icone nome="chevron-forward" cor={c.apagado} tamanho={18} /> : null}
    </Pressable>
  );
}

/**
 * Uma linha das listas agrupadas (`Grupo`): ícone, título, texto e, à direita, um valor, um controle ou a seta.
 * `children` aparece embaixo, na largura toda (ex.: as opções do tema).
 */
export function LinhaDeLista({
  icone,
  tom,
  titulo,
  texto,
  valor,
  corValor,
  direita,
  onPress,
  rotulo,
  children,
}: {
  icone: NomeIcone;
  tom: Tom;
  titulo: string;
  texto?: string;
  valor?: string;
  corValor?: string;
  direita?: ReactNode;
  onPress?: () => void;
  /** Rótulo de acessibilidade, quando o título sozinho não basta. */
  rotulo?: string;
  children?: ReactNode;
}) {
  const c = useCores();
  return (
    <Pressable
      accessibilityRole={onPress ? 'button' : undefined}
      accessibilityLabel={rotulo}
      disabled={!onPress}
      onPress={onPress}
      style={({ pressed }) => [{ paddingVertical: 12, paddingHorizontal: 14, gap: 12 }, pressed ? { backgroundColor: c.elevado } : null]}>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12 }}>
        <QuadradoIcone icone={icone} tom={tom} tamanho={38} />
        <View style={{ flex: 1, minWidth: 0, gap: 2 }}>
          <Text style={[fonte('600'), { fontSize: 14.5, color: c.texto }]} numberOfLines={2}>
            {titulo}
          </Text>
          {texto ? <Text style={[fonte(), { fontSize: 12.5, color: c.apagado, lineHeight: 17 }]}>{texto}</Text> : null}
        </View>
        {valor ? <Text style={[fonte('700'), { fontSize: 14.5, color: corValor ?? c.texto }]}>{valor}</Text> : null}
        {direita ?? (onPress ? <Icone nome="chevron-forward" cor={c.apagado} tamanho={18} /> : null)}
      </View>
      {children}
    </Pressable>
  );
}

/** Título de seção com um link opcional à direita ("Ver tudo"). */
export function Secao({ titulo, link, onLink }: { titulo: string; link?: string; onLink?: () => void }) {
  const c = useCores();
  return (
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'baseline', marginTop: 10 }}>
      <Text style={[fonte('700'), { fontSize: 16, color: c.texto }]}>{titulo}</Text>
      {link ? (
        <Pressable accessibilityRole="link" onPress={onLink} hitSlop={8}>
          <Text style={[fonte('600'), { fontSize: 13, color: c.link }]}>{link}</Text>
        </Pressable>
      ) : null}
    </View>
  );
}

const s = StyleSheet.create({
  destaque: { borderRadius: 22, padding: 20, gap: 6, overflow: 'hidden' },
  bolha: { position: 'absolute', right: -40, top: -40, width: 170, height: 170, borderRadius: 85, backgroundColor: 'rgba(255,255,255,0.07)' },
  branco: { ...fonte(), color: '#fff' },
  mini: { flex: 1, backgroundColor: 'rgba(255,255,255,0.1)', borderRadius: 14, paddingVertical: 10, paddingHorizontal: 12 },
  item: { flexDirection: 'row', alignItems: 'center', gap: 12, padding: 16, borderRadius: RAIO, borderWidth: 1 },
  coluna: { flexDirection: 'column', alignItems: 'stretch', gap: 12 },
  passo: { width: 26, height: 26, borderRadius: 13, alignItems: 'center', justifyContent: 'center' },
  avatar: { width: 46, height: 46, borderRadius: 23, alignItems: 'center', justifyContent: 'center', backgroundColor: '#3355ff' },
  sino: { width: 46, height: 46, borderRadius: 13, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  voltar: { width: 40, height: 40, borderRadius: 20, borderWidth: 1, alignItems: 'center', justifyContent: 'center' },
  contador: { position: 'absolute', top: -6, right: -6, minWidth: 20, height: 20, borderRadius: 10, paddingHorizontal: 4, borderWidth: 2, alignItems: 'center', justifyContent: 'center' },
});

/**
 * Topo das telas: botão de voltar (nas telas que abrem por cima das abas), título, subtítulo
 * e um espaço à direita (ex.: o seletor de mês).
 */
export function Cabecalho({ titulo, sub, voltar, direita }: { titulo: string; sub?: string; voltar?: boolean; direita?: ReactNode }) {
  const c = useCores();
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 12, marginTop: 4 }}>
      {voltar ? (
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="Voltar"
          onPress={() => (router.canGoBack() ? router.back() : router.replace('/inicio'))}
          hitSlop={6}
          style={({ pressed }) => [s.voltar, { backgroundColor: pressed ? c.elevado : c.cartao, borderColor: c.borda }]}>
          <Icone nome="chevron-back" cor={c.texto} tamanho={20} />
        </Pressable>
      ) : null}
      <View style={{ flex: 1 }}>
        <Text style={[fonte('800'), { fontSize: 24, letterSpacing: -0.4, color: c.texto }]}>{titulo}</Text>
        {sub ? <Text style={[fonte(), { fontSize: 14, color: c.texto2 }]}>{sub}</Text> : null}
      </View>
      {direita ? <View>{direita}</View> : null}
    </View>
  );
}
