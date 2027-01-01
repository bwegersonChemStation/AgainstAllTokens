import { Component, Input } from '@angular/core';

export interface Alternative {
  token: string;
  logprob: number;
  probability: number;
  /** Raw UTF-8 bytes, sent only when the token is not a whole character. */
  bytes?: number[] | null;
}

export interface TokenInfo extends Alternative {
  /** True for reasoning that the model produced before its answer. */
  reasoning?: boolean;
  alternatives: Alternative[];
}

export function visibleTokenText(token: string): string {
  return token.replace(/\r\n/g, '↵').replace(/[\r\n]/g, '↵').replace(/\t/g, '⇥').replace(/ /g, '·');
}

export function formatBytes(bytes: number[]): string {
  return bytes.map(byte => byte.toString(16).toUpperCase().padStart(2, '0')).join(' ');
}

/** Text for a token that always shows something, even if the token is empty or part of a character. */
export function describeToken(token: Alternative): string {
  if (token.token) return visibleTokenText(token.token);
  return token.bytes?.length ? `<${formatBytes(token.bytes)}>` : '∅';
}

@Component({
  selector: 'app-token-inspector',
  templateUrl: './token-inspector.html',
  styleUrl: './token-inspector.css',
})
export class TokenInspector {
  @Input() token: TokenInfo | null = null;
  @Input() pinned = false;

  rankedAlternatives(): Alternative[] {
    return [...(this.token?.alternatives ?? [])].sort((a, b) => b.probability - a.probability);
  }

  percent(probability: number): string {
    const percent = probability * 100;
    if (percent > 0 && percent < 0.01) return '<0.01%';
    if (percent < 100 && percent > 99.99) return '>99.99%';
    return `${Number(percent.toFixed(2))}%`;
  }

  exactPercent(probability: number): string {
    return `${probability * 100}%`;
  }

  readonly describeToken = describeToken;
  readonly formatBytes = formatBytes;
}
