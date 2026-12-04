using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PragFy.Domain.Categorias;
using PragFy.Domain.Diagnosticos;
using PragFy.Domain.IA;
using PragFy.Domain.OpenFinance;
using PragFy.Domain.Plano;
using PragFy.Domain.Usuarios;
using PragFy.Infrastructure.Persistencia;
using PragFy.Infrastructure.Plano;
using PragFy.Infrastructure.Protecao;

namespace PragFy.Infrastructure.IA;

/// <summary>
/// Junta os dados do usuário logado (já calculados pelo código), chama a IA, confere o que voltou,
/// salva e registra o uso. A IA nunca vê CPF, nome ou número de conta.
/// </summary>
public sealed class ServicoIA(
    PragFyDbContext db, IAssistenteIA ia, ServicoPlano plano, ProtecaoDeTexto protecao, IUsuarioAtual usuario, TimeProvider relogio)
{
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    public const int MaximoPendentesPorVez = 40;
    public const int TamanhoMaximoPergunta = 500;

    public bool Configurado => ia.Configurado;

    /// <summary>
    /// A IA pode ser usada para o usuário atual: o servidor tem a chave e o usuário não desligou a IA nas configurações.
    /// Os caminhos automáticos (sincronização, lote mensal) conferem isto antes de chamar a IA.
    /// </summary>
    public async Task<bool> LigadaAsync(CancellationToken ct) => ia.Configurado && await UsuarioQuerIAAsync(ct);

    /// <summary>Toda ação que chama a IA passa por aqui: com a IA desligada pelo usuário, nada é enviado.</summary>
    private async Task GarantirQueUsuarioQuerIAAsync(CancellationToken ct)
    {
        if (!await UsuarioQuerIAAsync(ct))
            throw new IaDesligadaException();
    }

    private async Task<bool> UsuarioQuerIAAsync(CancellationToken ct) =>
        usuario.Id is { } id && await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.IaAtivada).SingleOrDefaultAsync(ct);

    // ── Leitura do diagnóstico ───────────────────────────────────────────

    public async Task<(LeituraDiagnostico Leitura, DateTimeOffset GeradaEm)?> ObterLeituraAsync(CancellationToken ct)
    {
        var l = await db.LeiturasIA.AsNoTracking().SingleOrDefaultAsync(ct);
        return l is null ? null : (JsonSerializer.Deserialize<LeituraDiagnostico>(protecao.AbrirLeitura(l.ConteudoProtegido), AssistenteClaude.Json)!, l.GeradaEm);
    }

    /// <returns>Nulo quando o usuário ainda não respondeu o diagnóstico.</returns>
    public async Task<(LeituraDiagnostico Leitura, DateTimeOffset GeradaEm)?> GerarLeituraAsync(CancellationToken ct)
    {
        await GarantirQueUsuarioQuerIAAsync(ct);
        var contexto = await ContextoGeralAsync(incluirTextoLivre: true, ct);
        if (contexto is null) return null;

        var r = await ia.LerDiagnosticoAsync(contexto, ct);
        var leitura = r.Valor with
        {
            Titulo = ValidacaoIA.Cortar(r.Valor.Titulo, 80),
            Resumo = ValidacaoIA.Cortar(r.Valor.Resumo, 800),
            PontosDeAtencao = r.Valor.PontosDeAtencao.Take(3).Select(p => ValidacaoIA.Cortar(p, 200)).ToList(),
            OQueEstaBom = r.Valor.OQueEstaBom.Take(3).Select(p => ValidacaoIA.Cortar(p, 200)).ToList(),
            PrimeiroPasso = ValidacaoIA.Cortar(r.Valor.PrimeiroPasso, 250),
        };

        var agora = relogio.GetUtcNow();
        var protegido = protecao.ProtegerLeitura(JsonSerializer.Serialize(leitura, AssistenteClaude.Json));
        var existente = await db.LeiturasIA.SingleOrDefaultAsync(ct);
        if (existente is null) db.LeiturasIA.Add(LeituraIA.Criar(usuario.Id!, protegido, agora));
        else existente.Trocar(protegido, agora);
        Registrar("leitura", r.Uso, agora);
        await db.SaveChangesAsync(ct);
        return (leitura, agora);
    }

    // ── Economias ────────────────────────────────────────────────────────

    /// <returns>Nulo sem diagnóstico; lista vazia quando ainda não há gastos do Open Finance para analisar.</returns>
    public async Task<IReadOnlyList<EconomiaSugerida>?> GerarEconomiasAsync(CancellationToken ct)
    {
        await GarantirQueUsuarioQuerIAAsync(ct);
        var contexto = await ContextoGeralAsync(incluirTextoLivre: false, ct);
        if (contexto is null) return null;

        var gastos = await GastosPorCategoriaAsync(ct);
        if (gastos.Count == 0) return [];

        var r = await ia.SugerirEconomiasAsync(contexto, gastos, ct);
        var validadas = ValidacaoIA.Economias(r.Valor, gastos);

        var agora = relogio.GetUtcNow();
        var anteriores = await db.EconomiasSugeridas.ToListAsync(ct);
        var escolhidas = anteriores.Where(e => e.Escolhida).Select(e => e.CategoriaId).ToHashSet();
        db.EconomiasSugeridas.RemoveRange(anteriores);
        await db.SaveChangesAsync(ct);

        var novas = validadas.Select(v => EconomiaSugerida.Criar(usuario.Id!, v, escolhidas.Contains(v.CategoriaId), agora)).ToList();
        db.EconomiasSugeridas.AddRange(novas);
        Registrar("economias", r.Uso, agora);
        await db.SaveChangesAsync(ct);
        return novas;
    }

    /// <summary>Gasto médio por categoria nos últimos 3 meses completos, só onde dá para economizar.</summary>
    internal async Task<IReadOnlyList<GastoDaCategoria>> GastosPorCategoriaAsync(CancellationToken ct)
    {
        var (inicio, fim) = JanelaDeMeses();
        var saidas = await db.Transacoes.AsNoTracking()
            .Where(t => t.Data >= inicio && t.Data < fim && t.Direcao == Direcao.Saida && t.CategoriaId != null)
            .Select(t => new { t.Data, t.Valor, t.CategoriaId, t.Descricao })
            .ToListAsync(ct);
        var meses = saidas.Select(t => (t.Data.Year, t.Data.Month)).Distinct().Count();
        if (meses == 0) return [];
        var proprias = await NomesDasCategoriasDoUsuarioAsync(ct);

        return saidas
            .Where(t => CatalogoCategorias.Obter(t.CategoriaId!) is { Tipo: TipoMovimento.Despesa })
            .GroupBy(t => t.CategoriaId!)
            .Select(g =>
            {
                var c = CatalogoCategorias.Obter(g.Key)!;
                return new GastoDaCategoria(g.Key, proprias.GetValueOrDefault(g.Key, c.Nome), c.GrupoId ?? "", decimal.Round(g.Sum(t => t.Valor) / meses, 2), g.Count(),
                    g.Select(t => ValidacaoIA.Mascarar(t.Descricao)).Distinct().Take(4).ToList());
            })
            .OrderByDescending(g => g.MediaMensal)
            .ToList();
    }

    // ── Categorias das pendentes ─────────────────────────────────────────

    /// <returns>Quantas pendentes ganharam sugestão.</returns>
    public async Task<int> SugerirCategoriasAsync(CancellationToken ct)
    {
        await GarantirQueUsuarioQuerIAAsync(ct);
        var pendentes = await db.Transacoes
            .Where(t => t.CategoriaId == null && t.SugestaoCategoriaId == null)
            .OrderByDescending(t => t.Data).Take(MaximoPendentesPorVez)
            .ToListAsync(ct);
        if (pendentes.Count == 0) return 0;

        var pedidas = pendentes.Select(t => new TransacaoParaIA(t.Id, ValidacaoIA.Mascarar(t.DescricaoOriginal ?? t.Descricao), t.Valor, t.Direcao,
            t.CategoriaAgregador, t.Data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))).ToList();
        var r = await ia.SugerirCategoriasAsync(pedidas, ct);
        var validas = ValidacaoIA.Categorias(r.Valor, pedidas);

        foreach (var s in validas)
            pendentes.Single(t => t.Id == s.TransacaoId).Sugerir(s.CategoriaId, s.Porque);
        Registrar("categorias", r.Uso, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return validas.Count;
    }

    // ── Pergunte à IA ────────────────────────────────────────────────────

    public async Task<string> ResponderAsync(string pergunta, string? sobre, CancellationToken ct)
    {
        await GarantirQueUsuarioQuerIAAsync(ct);
        var contexto = await ContextoGeralAsync(incluirTextoLivre: false, ct) ?? "A pessoa ainda não respondeu o diagnóstico.";
        if (!string.IsNullOrWhiteSpace(sobre))
            contexto += $"\n\nA pergunta é sobre: {ValidacaoIA.Cortar(sobre, 200)}";

        var r = await ia.ResponderAsync(contexto, ValidacaoIA.Mascarar(pergunta.Trim()), ct);
        Registrar("pergunta", r.Uso, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return ValidacaoIA.Cortar(r.Valor, 3000);
    }

    // ── Análise mensal ───────────────────────────────────────────────────

    /// <summary>Gera agora a análise do mês informado (ou do último mês completo) do usuário logado.</summary>
    public async Task<AnaliseMensal?> GerarAnaliseAsync(string? mes, CancellationToken ct)
    {
        await GarantirQueUsuarioQuerIAAsync(ct);
        mes ??= MesAnterior();
        var contexto = await ContextoDaAnaliseAsync(mes, ct);
        if (contexto is null) return null;

        var r = await ia.AnalisarMesAsync(contexto, ct);
        var analise = await SalvarAnaliseAsync(usuario.Id!, mes, r.Valor, ct);
        Registrar("analise", r.Uso, relogio.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return analise;
    }

    /// <summary>Salva a análise de um mês (troca a anterior do mesmo mês). Usado também pelo lote.</summary>
    public async Task<AnaliseMensal> SalvarAnaliseAsync(string usuarioId, string mes, AnaliseProposta proposta, CancellationToken ct)
    {
        var antiga = await db.AnalisesMensais.SingleOrDefaultAsync(a => a.Mes == mes, ct);
        if (antiga is not null) db.AnalisesMensais.Remove(antiga);
        var nova = AnaliseMensal.Criar(usuarioId, mes, proposta, relogio.GetUtcNow());
        db.AnalisesMensais.Add(nova);
        await db.SaveChangesAsync(ct);
        return nova;
    }

    /// <summary>Contexto da análise: resumo do mês, do mês anterior, a fase e a análise anterior.</summary>
    public async Task<string?> ContextoDaAnaliseAsync(string mes, CancellationToken ct)
    {
        var geral = await ContextoGeralAsync(incluirTextoLivre: false, ct);
        if (geral is null) return null;

        var inicio = DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var proprias = await NomesDasCategoriasDoUsuarioAsync(ct);
        async Task<object> Resumo(DateOnly de)
        {
            var transacoes = await db.Transacoes.AsNoTracking().Where(t => t.Data >= de && t.Data < de.AddMonths(1)).ToListAsync(ct);
            var r = CalculoResumoMensal.Calcular(transacoes);
            return new
            {
                mes = de.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                entradas = r.Entradas, saidas = r.Saidas, resultado = r.Resultado, pendentes = r.Pendentes,
                saidasPorCategoria = r.SaidasPorCategoria.Select(c => new
                {
                    categoria = proprias.GetValueOrDefault(c.CategoriaId) ?? CatalogoCategorias.Obter(c.CategoriaId)?.Nome, total = c.Total,
                }),
            };
        }

        var anterior = await db.AnalisesMensais.AsNoTracking().Where(a => string.Compare(a.Mes, mes) < 0)
            .OrderByDescending(a => a.Mes).Select(a => new { a.Mes, a.Titulo, a.ProximoMes }).FirstOrDefaultAsync(ct);

        return $"{geral}\n\nMês analisado:\n{Prompts.Dados(await Resumo(inicio))}\n\nMês anterior:\n{Prompts.Dados(await Resumo(inicio.AddMonths(-1)))}"
             + (anterior is null ? "" : $"\n\nAnálise anterior:\n{Prompts.Dados(anterior)}");
    }

    /// <summary>
    /// Os nomes das categorias que o usuário criou. Vão para a IA como as do catálogo: são texto do próprio usuário,
    /// não nome de pessoa ou loja.
    /// </summary>
    private Task<Dictionary<string, string>> NomesDasCategoriasDoUsuarioAsync(CancellationToken ct) =>
        db.CategoriasDoUsuario.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

    public string MesAnterior()
    {
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Brasilia).DateTime);
        return new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    // ── Contexto comum ───────────────────────────────────────────────────

    /// <summary>Fase, números do mês, dívidas e respostas do diagnóstico, prontos para a IA.</summary>
    private async Task<string?> ContextoGeralAsync(bool incluirTextoLivre, CancellationToken ct)
    {
        var ctx = await plano.MontarAsync(ct);
        if (ctx is null) return null;

        var s = ctx.Situacao;
        var fase = DeterminacaoFase.Determinar(s);
        var d = ctx.Diagnostico;
        string Rotulo(IReadOnlyList<Opcao> opcoes, string id) => opcoes.FirstOrDefault(o => o.Id == id)?.Rotulo ?? id;

        var dados = new
        {
            fase = new { numero = (int)fase.Fase, motivo = fase.Motivo },
            numerosDoMes = new
            {
                origem = s.Origem == OrigemDosNumeros.OpenFinance ? "contas conectadas (mês típico dos últimos meses)" : "informado pela pessoa",
                renda = s.RendaMensal, custoDeVida = s.CustoDeVidaMensal, parcelasEJuros = s.PagamentoDividasMensal,
                resultado = s.ResultadoMensal, reserva = s.ReservaAtual, metaDaReserva = s.MetaReserva,
                economiasJaEscolhidas = s.EconomiasEscolhidas,
            },
            mesTipico = ctx.Perfil is { } p ? new
            {
                rendaFixa = p.RendaFixa, rendaVariavel = p.RendaVariavelTipica, gastoFixo = p.GastoFixo, gastoVariavel = p.GastoVariavelTipico,
                // Só a categoria: nomes de pessoas e lojas não vão para a IA
                fixos = p.Fixos.Take(15).Select(f => new { categoria = f.CategoriaId ?? "sem categoria", f.Direcao, valorTipico = f.ValorTipico }),
                foraDoPadraoNoPeriodo = p.ForaDoPadrao.Sum(f => f.Valor),
                rendaExtraNoPeriodo = p.RendaExtra.Sum(r => r.Valor),
            } : null,
            dividas = s.Dividas.Select(x => new
            {
                x.Nome, x.Tipo, saldo = x.Saldo, jurosAoMes = $"{x.TaxaMensal * 100:0.##}%{(x.TaxaEstimada ? " (média do mercado)" : "")}", cara = x.Cara,
            }),
            diagnostico = new
            {
                rendaVemDe = Rotulo(OpcoesDiagnostico.Vinculo, d.Vinculo),
                dependentes = Rotulo(OpcoesDiagnostico.Dependentes, d.Dependentes),
                gastoGrandePrevisto = Rotulo(OpcoesDiagnostico.GastoGrande, d.GastoGrande),
                outraDivida = Rotulo(OpcoesDiagnostico.OutraDivida, d.OutraDivida),
                investe = Rotulo(OpcoesDiagnostico.Investe, d.Investe),
                objetivos = d.Objetivos.Select(o => Rotulo(OpcoesDiagnostico.Objetivos, o)),
                seODinheiroCaisse20PorCento = Rotulo(OpcoesDiagnostico.ReacaoQueda, d.ReacaoQueda),
                experienciaComInvestimentos = Rotulo(OpcoesDiagnostico.Experiencia, d.Experiencia),
                comAsPalavrasDela = incluirTextoLivre && ctx.TextoLivre is { } t ? ValidacaoIA.Mascarar(t) : null,
            },
        };
        return $"Dados da pessoa (calculados pelo sistema):\n{Prompts.Dados(dados)}";
    }

    /// <summary>Os gastos por categoria olham só os meses mais recentes: são os que a pessoa lembra.</summary>
    private const int MesesParaGastosPorCategoria = 3;

    private (DateOnly Inicio, DateOnly Fim) JanelaDeMeses()
    {
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Brasilia).DateTime);
        var fim = new DateOnly(hoje.Year, hoje.Month, 1);
        return (fim.AddMonths(-MesesParaGastosPorCategoria), fim);
    }

    private void Registrar(string tarefa, UsoDaChamada uso, DateTimeOffset agora) =>
        db.UsosIA.Add(UsoIA.Registrar(usuario.Id!, tarefa, uso, agora));
}
