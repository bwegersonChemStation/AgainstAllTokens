import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TokenInspector, TokenInfo, describeToken, formatBytes, visibleTokenText } from './token-inspector';

interface GenerateRequest {
  systemPrompt: string | null;
  prompt: string;
  temperature: number;
  maxTokens: number;
  topLogprobs: number;
}

interface GenerateResponse {
  fullText: string;
  model: string;
  finishReason?: string | null;
  tokens: TokenInfo[];
}

@Component({
  selector: 'app-root',
  imports: [FormsModule, NgTemplateOutlet, TokenInspector],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit, OnDestroy {
  systemPrompt = '';
  prompt = '';
  temperature = 0.7;
  maxTokens = 128;
  topLogprobs = 5;
  readonly loading = signal(false);
  readonly health = signal('Checking');
  readonly error = signal('');
  readonly result = signal<GenerateResponse | null>(null);
  readonly hovered = signal<TokenInfo | null>(null);
  readonly pinned = signal<TokenInfo | null>(null);
  readonly selected = computed(() => this.pinned() ?? this.hovered());
  readonly reasoningTokens = computed(() => this.result()?.tokens.filter(token => token.reasoning) ?? []);
  readonly answerTokens = computed(() => this.result()?.tokens.filter(token => !token.reasoning) ?? []);
  private healthTimer?: ReturnType<typeof setInterval>;

  ngOnInit(): void {
    void this.checkHealth();
    this.healthTimer = setInterval(() => void this.checkHealth(), 15000);
  }

  ngOnDestroy(): void {
    clearInterval(this.healthTimer);
  }

  async checkHealth(): Promise<void> {
    try {
      const response = await fetch('/api/health');
      this.health.set(response.ok ? 'Connected' : 'Unavailable');
    } catch {
      this.health.set('Unavailable');
    }
  }

  async generate(): Promise<void> {
    if (!this.prompt.trim() || this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.result.set(null);
    this.hovered.set(null);
    this.pinned.set(null);
    try {
      const request: GenerateRequest = {
        systemPrompt: this.systemPrompt,
        prompt: this.prompt,
        temperature: Number(this.temperature),
        maxTokens: Number(this.maxTokens),
        topLogprobs: Number(this.topLogprobs),
      };
      const response = await fetch('/api/generate', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(request),
      });
      if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.detail || `Request failed (HTTP ${response.status}).`);
      }
      this.result.set(await response.json() as GenerateResponse);
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'Generation failed.');
    } finally {
      this.loading.set(false);
      void this.checkHealth();
    }
  }

  confidence(probability: number): string {
    return probability >= 0.7 ? 'high' : probability >= 0.3 ? 'medium' : 'low';
  }

  togglePin(token: TokenInfo, event?: Event): void {
    event?.preventDefault();
    this.hovered.set(token);
    this.pinned.update(pinned => pinned === token ? null : token);
  }

  readonly describeToken = describeToken;

  /**
   * Splits a token so that each run of line breaks gets a marker where it occurs. CSS draws the markers,
   * so they are never copied. Tokens that would otherwise have no width get a marker too.
   */
  tokenParts(token: TokenInfo): { text: string; marker: string | null }[] {
    if (!token.token) return [{ text: '', marker: token.bytes?.length ? formatBytes(token.bytes) : '∅' }];
    return token.token.split(/([\r\n]+)/).filter(text => text)
      .map(text => ({ text, marker: /[\r\n]/.test(text) ? visibleTokenText(text) : null }));
  }

  isWhitespaceToken(token: string): boolean {
    return token.length > 0 && /^\s+$/.test(token);
  }
}
