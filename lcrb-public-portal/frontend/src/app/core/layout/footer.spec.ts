import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { BCGovFooter } from './footer';

describe('BCGovFooter', () => {
  it('shows the acknowledgement, the links and the copyright of this year', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(BCGovFooter);
    await fixture.whenStable();
    const footer = (fixture.nativeElement as HTMLElement).querySelector('footer')!;
    expect(footer.textContent).toContain('acknowledges the territories of First Nations');
    expect(footer.textContent).toContain(
      `© ${new Date().getFullYear()} Government of British Columbia.`,
    );
    const links = footer.querySelectorAll('nav[aria-label="Footer"] a');
    expect([...links].map((a) => a.textContent)).toEqual([
      'Home',
      'Disclaimer',
      'Privacy',
      'Accessibility',
      'Copyright',
    ]);
  });
});
