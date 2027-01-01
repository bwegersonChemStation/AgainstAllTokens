import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TokenInspector, TokenInfo, visibleTokenText } from './token-inspector';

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
  tokens: TokenInfo[];
}

@Component({
  selector: 'app-root',
  imports: [FormsModule, TokenInspector],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit, OnDestroy {
  systemPrompt = '';
  prompt = '';
  temperature = 0.7;
  maxTokens = 128;
  topLogprobs = 5;
  loading = false;
  health = 'Checking';
  error = '';
  result: GenerateResponse | null = null;
  selected: TokenInfo | null = null;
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
      this.health = response.ok ? 'Connected' : 'Unavailable';
    } catch {
      this.health = 'Unavailable';
    }
  }

  async generate(): Promise<void> {
    if (!this.prompt.trim() || this.loading) return;
    this.loading = true;
    this.error = '';
    this.result = null;
    this.selected = null;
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
      this.result = await response.json() as GenerateResponse;
    } catch (error) {
      this.error = error instanceof Error ? error.message : 'Generation failed.';
    } finally {
      this.loading = false;
      void this.checkHealth();
    }
  }

  confidence(probability: number): string {
    return probability >= 0.7 ? 'high' : probability >= 0.3 ? 'medium' : 'low';
  }

  displayToken(token: string): string {
    return visibleTokenText(token);
  }

  isWhitespaceToken(token: string): boolean {
    return token.length > 0 && /^\s+$/.test(token);
  }
}
