// Monaco editor for QBSharp story scripts. Monaco is loaded from the jsDelivr CDN on first use (there is no
// single-file ESM build simple enough to self-host); the 'qbs' language is registered here.
const MONACO_VERSION = '0.52.2';

const KEYWORDS = ['Dim', 'As', 'If', 'Then', 'Else', 'End', 'While', 'For', 'Next', 'Do', 'Loop', 'Select', 'Case', 'Function', 'Sub',
    'Return', 'Not', 'And', 'Or', 'AndAlso', 'OrElse', 'Mod', 'Import', 'Class', 'Namespace', 'New', 'Public', 'Property', 'Me', 'Of'];
const LITERALS = ['True', 'False', 'Nothing'];

function loadMonaco() {
    if (window.monaco) return Promise.resolve();
    if (window.__monacoLoading) return window.__monacoLoading;
    window.__monacoLoading = new Promise((resolve, reject) => {
        const loader = document.createElement('script');
        loader.src = `https://cdn.jsdelivr.net/npm/monaco-editor@${MONACO_VERSION}/min/vs/loader.js`;
        loader.onerror = () => reject(new Error('Monaco could not be loaded from the CDN (offline?).'));
        loader.onload = () => {
            window.require.config({ paths: { vs: `https://cdn.jsdelivr.net/npm/monaco-editor@${MONACO_VERSION}/min/vs` } });
            window.require(['vs/editor/editor.main'], resolve, reject);
        };
        document.head.appendChild(loader);
    });
    return window.__monacoLoading;
}

/** Registers the 'qbs' language: colours, comments, brackets, and completion driven by the engine's real API. */
function registerQbs(api) {
    if (monaco.languages.getLanguages().some(l => l.id === 'qbs')) return;
    monaco.languages.register({ id: 'qbs', extensions: ['.bas'] });
    monaco.languages.setLanguageConfiguration('qbs', {
        comments: { lineComment: "'" },
        brackets: [['(', ')']],
        autoClosingPairs: [{ open: '(', close: ')' }, { open: '"', close: '"', notIn: ['string'] }],
        surroundingPairs: [{ open: '(', close: ')' }, { open: '"', close: '"' }],
    });
    monaco.languages.setMonarchTokensProvider('qbs', {
        ignoreCase: true,
        keywords: KEYWORDS, literals: LITERALS,
        tokenizer: {
            root: [
                [/'.*$/, 'comment'],
                [/"/, { token: 'string', next: '@string' }],
                [/\d+(\.\d+)?/, 'number'],
                [/[A-Za-z_]\w*/, { cases: { '@keywords': 'keyword', '@literals': 'constant', '@default': 'identifier' } }],
                [/[=<>+\-*\/\\^&]+/, 'operator'],
            ],
            string: [[/[^"]+/, 'string'], [/""/, 'string.escape'], [/"/, { token: 'string', next: '@pop' }]],
        },
    });

    const K = monaco.languages.CompletionItemKind;
    monaco.languages.registerCompletionItemProvider('qbs', {
        triggerCharacters: ['.'],
        provideCompletionItems(model, position) {
            const word = model.getWordUntilPosition(position);
            const range = { startLineNumber: position.lineNumber, endLineNumber: position.lineNumber, startColumn: word.startColumn, endColumn: word.endColumn };
            const before = model.getLineContent(position.lineNumber).slice(0, position.column - 1);
            const suggestions = [];
            if (/\.\w*$/.test(before)) {
                // after a dot: the members of the object (Story / Game exactly, any other variable: the builders)
                const m = before.match(/(\w+)\.\w*$/);
                const owner = m && (m[1].toLowerCase() === 'story' ? 'Story' : m[1].toLowerCase() === 'game' || m[1].toLowerCase() === 'g' ? 'Game' : m[1].toLowerCase() === 'lang' ? 'Lang' : null);
                const seen = new Set();
                for (const x of api.members) {
                    if (owner && x.owner !== owner) continue;
                    if (!owner && (x.owner === 'Story' || x.owner === 'Game' || x.owner === 'Lang')) continue;
                    const key = x.owner + '.' + x.name;
                    if (seen.has(key)) continue; seen.add(key);
                    suggestions.push({
                        label: x.name, kind: x.kind === 'method' ? K.Method : K.Property, range,
                        detail: `${x.owner}: ${x.signature}${x.kind === 'method' ? ' -> ' + x.returns : ''}`,
                        insertText: x.kind === 'method' ? x.name + '($0)' : x.name,
                        insertTextRules: monaco.languages.CompletionItemInsertTextRule.InsertAsSnippet,
                    });
                }
                return { suggestions };
            }
            for (const g of api.globals) suggestions.push({ label: g, kind: K.Variable, range, insertText: g, detail: 'global object' });
            for (const h of api.hooks) suggestions.push({
                label: h.name, kind: K.Snippet, range, detail: h.description, insertText: h.template,
                insertTextRules: monaco.languages.CompletionItemInsertTextRule.InsertAsSnippet,
            });
            for (const k of KEYWORDS) suggestions.push({ label: k, kind: K.Keyword, range, insertText: k });
            return { suggestions };
        },
    });

    monaco.editor.defineTheme('cyberquest', {
        base: 'vs-dark', inherit: true,
        rules: [
            { token: 'keyword', foreground: 'ff2d95', fontStyle: 'bold' },
            { token: 'constant', foreground: 'ffd23f' },
            { token: 'string', foreground: '39ff88' },
            { token: 'number', foreground: '00f0ff' },
            { token: 'comment', foreground: '6b6f99', fontStyle: 'italic' },
        ],
        colors: { 'editor.background': '#0b0b1e', 'editorLineNumber.foreground': '#4a4f6a', 'editor.lineHighlightBackground': '#14123a' },
    });
}

/** One Monaco editor with one model per open file (so undo history and cursor survive switching files). */
export class MonacoHost {
    constructor(editor, dotnet) {
        this.editor = editor; this.dotnet = dotnet;
        this.models = new Map(); this.path = null; this.timer = null;
        editor.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyCode.KeyS, () => dotnet.invokeMethodAsync('NotifySave'));
    }

    /** Shows a file; the text is only used the first time (afterwards the model owns it). */
    openModel(path, text) {
        let model = this.models.get(path);
        if (!model) {
            model = monaco.editor.createModel(text, 'qbs', monaco.Uri.parse('file:///' + path));
            model.onDidChangeContent(() => {
                clearTimeout(this.timer);
                this.timer = setTimeout(() => this.dotnet.invokeMethodAsync('NotifyChanged', path, model.getValue()), 350);
            });
            this.models.set(path, model);
        }
        this.path = path;
        this.editor.setModel(model);
    }

    /** Replaces the text of an open model from outside (e.g. after the file changed on disk). */
    setText(path, text) { const m = this.models.get(path); if (m && m.getValue() !== text) m.setValue(text); }

    /** Diagnostics of every file: [{file,line,column,length,isError,code,message}]. */
    setDiagnostics(list) {
        for (const [path, model] of this.models) {
            const markers = list.filter(d => d.file === path).map(d => ({
                severity: d.isError ? monaco.MarkerSeverity.Error : monaco.MarkerSeverity.Warning,
                message: `${d.code}: ${d.message}`,
                startLineNumber: d.line, startColumn: d.column, endLineNumber: d.line, endColumn: d.column + Math.max(1, d.length),
            }));
            monaco.editor.setModelMarkers(model, 'cyberquest', markers);
        }
    }

    reveal(line, column) {
        this.editor.revealLineInCenter(line);
        this.editor.setPosition({ lineNumber: line, column });
        this.editor.focus();
    }

    dispose() { for (const m of this.models.values()) m.dispose(); this.models.clear(); this.editor.dispose(); }
}

export async function create(element, dotnet, api) {
    await loadMonaco();
    registerQbs(api);
    const editor = monaco.editor.create(element, {
        language: 'qbs', theme: 'cyberquest', automaticLayout: true, minimap: { enabled: false },
        fontSize: 14, fontFamily: "'Cascadia Mono', Consolas, monospace", scrollBeyondLastLine: false, tabSize: 4,
    });
    return new MonacoHost(editor, dotnet);
}
