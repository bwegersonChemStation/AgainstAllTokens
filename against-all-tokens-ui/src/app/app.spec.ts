import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { TokenInspector } from './token-inspector';

describe('token visualization', () => {
  it('uses the requested generation defaults', () => {
    const app = TestBed.createComponent(App).componentInstance;
    expect(app.systemPrompt).toBe('');
    expect(app.prompt).toBe('');
    expect(app.temperature).toBe(0.7);
    expect(app.maxTokens).toBe(128);
    expect(app.topLogprobs).toBe(5);
  });

  it('uses the requested confidence boundaries', () => {
    const app = TestBed.createComponent(App).componentInstance;
    expect(app.confidence(0.7)).toBe('high');
    expect(app.confidence(0.699)).toBe('medium');
    expect(app.confidence(0.3)).toBe('medium');
    expect(app.confidence(0.299)).toBe('low');
  });

  it('ranks alternatives without changing the response order', () => {
    const inspector = TestBed.createComponent(TokenInspector).componentInstance;
    const alternatives = [
      { token: 'a', probability: 0.1, logprob: -2.302585 },
      { token: 'b', probability: 0.8, logprob: -0.223144 },
    ];
    inspector.token = { token: 'x', probability: 0.5, logprob: -0.693147, alternatives };
    expect(inspector.rankedAlternatives().map(item => item.token)).toEqual(['b', 'a']);
    expect(inspector.percent(0.502)).toBe('50.2%');
    expect(alternatives[0].token).toBe('a');
  });

  it('shows visible markers for whitespace in the inspector', () => {
    const inspector = TestBed.createComponent(TokenInspector).componentInstance;
    expect(inspector.describeToken({ token: '  \n\t', probability: 1, logprob: 0 })).toBe('··↵⇥');
  });

  it('describes empty tokens and parts of characters', () => {
    const inspector = TestBed.createComponent(TokenInspector).componentInstance;
    expect(inspector.describeToken({ token: '', probability: 1, logprob: 0 })).toBe('∅');
    expect(inspector.describeToken({ token: '', bytes: [240, 9], probability: 1, logprob: 0 })).toBe('<F0 09>');
  });

  it('rounds percentages without hiding very small or large ones', () => {
    const inspector = TestBed.createComponent(TokenInspector).componentInstance;
    expect(inspector.percent(0.30598135947268958)).toBe('30.6%');
    expect(inspector.percent(0.00000001)).toBe('<0.01%');
    expect(inspector.percent(0.9999999)).toBe('>99.99%');
    expect(inspector.percent(0)).toBe('0%');
    expect(inspector.percent(1)).toBe('100%');
  });
});

describe('page updates after network calls', () => {
  // These tests never call detectChanges(): the page has to redraw on its own.
  let pending: { url: string; respond: (body: unknown, status?: number) => void }[];
  let page: HTMLElement;

  const text = (selector: string) => page.querySelector(selector)?.textContent?.trim();
  const respond = async (url: string, body: unknown, status = 200) => {
    await vi.waitFor(() => expect(pending.some(call => call.url === url)).toBe(true));
    pending.splice(pending.findIndex(call => call.url === url), 1)[0].respond(body, status);
  };
  const startGenerating = async () => {
    const prompt = page.querySelector<HTMLTextAreaElement>('#prompt')!;
    prompt.value = 'Hi';
    prompt.dispatchEvent(new Event('input'));
    const button = page.querySelector<HTMLButtonElement>('button.generate')!;
    await vi.waitFor(() => expect(button.disabled).toBe(false));
    button.click();
    await vi.waitFor(() => expect(text('button.generate')).toBe('Generating…'));
  };

  beforeEach(async () => {
    pending = [];
    vi.stubGlobal('fetch', (url: string) => new Promise<Response>(resolve => {
      pending.push({ url, respond: (body, status = 200) => resolve(new Response(JSON.stringify(body), { status })) });
    }));
    const fixture = TestBed.createComponent(App);
    page = fixture.nativeElement;
    await fixture.whenStable();
    await vi.waitFor(() => expect(text('.health')).toBe('llama-server: Checking'));
  });

  afterEach(() => vi.unstubAllGlobals());

  it('shows the health check result', async () => {
    await respond('/api/health', {});
    await vi.waitFor(() => expect(text('.health')).toBe('llama-server: Connected'));
  });

  it('shows the generated tokens', async () => {
    await startGenerating();
    await respond('/api/generate', {
      fullText: 'Hello',
      model: 'test-model',
      tokens: [{ token: 'Hello', probability: 0.9, logprob: -0.105361, alternatives: [] }],
    });
    await vi.waitFor(() => expect(text('.token')).toBe('Hello'));
    expect(text('.model')).toBe('Model: test-model');
    expect(text('button.generate')).toBe('Generate');
  });

  it('shows a generation error', async () => {
    await startGenerating();
    await respond('/api/generate', { detail: 'llama-server is offline.' }, 502);
    await vi.waitFor(() => expect(text('.error')).toBe('llama-server is offline.'));
    expect(text('button.generate')).toBe('Generate');
  });

  const token = (text: string, extra = {}) => ({ token: text, probability: 0.9, logprob: -0.105361, alternatives: [], ...extra });
  const showTokens = async (tokens: unknown[], finishReason = 'stop') => {
    await startGenerating();
    await respond('/api/generate', { fullText: '', model: 'test-model', finishReason, tokens });
    await vi.waitFor(() => expect(page.querySelectorAll('.token').length).toBe(tokens.length));
    return [...page.querySelectorAll<HTMLElement>('.token')];
  };

  it('marks tokens that would otherwise be invisible without changing their text', async () => {
    const tokens = await showTokens([token('a'), token(':\n\n'), token('\nb\n'), token('', { bytes: [240, 159] }), token('')]);
    const shown = (element: HTMLElement) =>
      [...element.children].map(part => (part.getAttribute('data-marker') ?? '') + part.textContent!.trim()).join('');
    expect(tokens.map(shown)).toEqual(['a', ':↵↵', '↵b↵', 'F0 9F', '∅']);
    expect(page.querySelector('.tokens')!.textContent).toBe('a:\n\n\nb\n');
  });

  it('keeps a clicked token selected until it is clicked again', async () => {
    const [first, second] = await showTokens([token('one'), token('two')]);
    const inspected = () => text('.inspector dd');
    first.click();
    await vi.waitFor(() => expect(inspected()).toBe('one'));
    second.dispatchEvent(new Event('mouseenter'));
    await vi.waitFor(() => expect(first.getAttribute('aria-pressed')).toBe('true'));
    expect(inspected()).toBe('one');
    first.click();
    second.dispatchEvent(new Event('mouseenter'));
    await vi.waitFor(() => expect(inspected()).toBe('two'));
    second.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await vi.waitFor(() => expect(second.getAttribute('aria-pressed')).toBe('true'));
  });

  it('separates reasoning from the answer and reports a cut-off answer', async () => {
    await showTokens([token('thinking', { reasoning: true }), token('4')], 'length');
    expect(text('.reasoning .tokens')).toBe('thinking');
    expect(text('.output > .tokens')).toBe('4');
    expect(text('.cut-off')).toContain('incomplete');
  });
});
