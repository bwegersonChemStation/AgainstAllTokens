import { Component, Input } from '@angular/core';
import { JsonPipe } from '@angular/common';

export interface Alternative {
  token: string;
  logprob: number;
  probability: number;
}

export interface TokenInfo extends Alternative {
  alternatives: Alternative[];
}

@Component({
  selector: 'app-token-inspector',
  imports: [JsonPipe],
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
}
