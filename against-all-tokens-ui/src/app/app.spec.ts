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
    expect(inspector.displayToken('  \n\t')).toBe('··↵⇥');
  });
});
