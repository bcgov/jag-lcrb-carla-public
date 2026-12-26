/** B.C. Government site footer: territorial acknowledgement, help, links and copyright. */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BCLogo } from '@shared/ui/bc-gov/bc-logo';
import { path } from '@/app/route-registry';

@Component({
  selector: 'bc-gov-footer',
  imports: [RouterLink, BCLogo],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display: contents' },
  template: `
    <footer class="w-full">
      <div class="border-y-4 border-bc-gold-light bg-bc-dark text-sm text-white">
        <p class="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
          The B.C. Public Service acknowledges the territories of First Nations around B.C. and is
          grateful to carry out our work on these lands. We acknowledge the rights, interests,
          priorities, and concerns of all Indigenous Peoples — First Nations, Métis, and Inuit —
          respecting and acknowledging their distinct cultures, histories, rights, laws, and
          governments.
        </p>
      </div>
      <div class="bg-muted text-foreground">
        <!-- The space at the bottom keeps the assistant button off the text on a phone. -->
        <div class="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 pt-8 pb-24 md:pb-8">
          <div class="flex flex-col md:flex-row md:items-center md:justify-between gap-6">
            <!-- Logo and Help -->
            <div class="flex flex-wrap items-center gap-4">
              <bc-logo class="h-10" />
              <div class="text-sm">
                <p>We can help if you have any issues.</p>
                <a [routerLink]="path('public.contact')" class="text-muted-foreground underline"
                  >Call or email us</a
                >
              </div>
            </div>

            <nav aria-label="Footer" class="flex flex-wrap gap-x-6 gap-y-2 text-sm">
              <a routerLink="/" class="text-foreground hover:underline">Home</a>
              <a [routerLink]="path('public.disclaimer')" class="text-foreground hover:underline"
                >Disclaimer</a
              >
              <a [routerLink]="path('public.privacy')" class="text-foreground hover:underline"
                >Privacy</a
              >
              <a [routerLink]="path('public.accessibility')" class="text-foreground hover:underline"
                >Accessibility</a
              >
              <a [routerLink]="path('public.copyright')" class="text-foreground hover:underline"
                >Copyright</a
              >
            </nav>
          </div>
          <p class="mt-8 border-t border-input-hover pt-4 text-muted-foreground">
            © {{ year }} Government of British Columbia.
          </p>
        </div>
      </div>
    </footer>
  `,
})
export class BCGovFooter {
  protected readonly path = path;
  protected readonly year = new Date().getFullYear();
}
