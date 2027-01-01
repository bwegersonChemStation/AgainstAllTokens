import { Component, Input } from '@angular/core';

export interface Alternative {
  token: string;
  logprob: number;
  probability: number;
}

export interface TokenInfo extends Alternative {
  alternatives: Alternative[];
}

export function visibleTokenText(token: string): string {
  return token.replace(/\r\n/g, '↵').replace(/[\r\n]/g, '↵').replace(/\t/g, '⇥').replace(/ /g, '·');
}

@Component({
  selector: 'app-token-inspector',
  templateUrl: './token-inspector.html',
  styleUrl: './token-inspector.css',
})
export class TokenInspector {
  @Input() token: TokenInfo | null = null;

  rankedAlternatives(): Alternative[] {
    return [...(this.token?.alternatives ?? [])].sort((a, b) => b.probability - a.probability);
  }

  percent(probability: number): string {
    return `${probability * 100}%`;
  }

  displayToken(token: string): string {
    return visibleTokenText(token);
  }
}
