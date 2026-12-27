import { bootstrapApplication } from '@angular/platform-browser';
import { ComponentPage } from './component-page';
import { SampleForm } from './sample-form';

bootstrapApplication(location.hash === '#form' ? SampleForm : ComponentPage).catch((err) =>
  console.error(err),
);
